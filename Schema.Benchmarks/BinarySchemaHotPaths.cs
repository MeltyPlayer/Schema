using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Text;

using BenchmarkDotNet.Attributes;

using schema.binary;
using schema.binary.attributes;
using schema.binary.types.color;
using schema.binary.types.data;
using schema.binary.types.math;
using schema.text.reader;
using schema.text.writer;


namespace benchmarks;

[MemoryDiagnoser]
public partial class BinarySchemaHotPaths {
  private const int N_SCALARS_ = 2000;
  private const int N_ITEMS_ = 256;
  private const int N_VERTICES_ = 512;

  private byte[] scalarBytes_ = [];
  private byte[] specialBytes_ = [];
  private byte[] stringBytes_ = [];
  private byte[] fixedStringBytes_ = [];
  private byte[] floatArrayPacketBytes_ = [];
  private byte[] refClassArrayPacketBytes_ = [];
  private byte[] pointersPacketBytes_ = [];
  private string textSinglesPayload_ = "";
  private float[] floatDst_ = new float[N_SCALARS_];
  private int[] int24Dst_ = new int[N_SCALARS_];
  private string[] expectedNodeNames_ = [];

  private VertexMeshPacket meshToWrite_ = new();
  private FloatArrayPacket floatArrayToWrite_ = new();
  private RefClassArrayPacket refClassArrayToWrite_ = new();
  private SchemaTypesPacket schemaTypesToWrite_ = new();
  private byte[] schemaTypesPacketBytes_ = [];
  private ChunkedDocument chunksDocToWrite_ = new();
  private byte[] chunksDocBytes_ = [];
  private byte[] magicChunkBytes_ = [];
  private MagicMeshPacket magicChunkToWrite_ = new();
  private PinnedByteMemoryManager? nonArrayMemoryOwner_;
  private ReadOnlyMemory<byte> nonArrayFloatPacketMemory_;
  private PinnedByteMemoryManager? nonArrayMixedMemoryOwner_;
  private ReadOnlyMemory<byte> nonArrayMixedMemory_;
  private SchemaTypesPacket schemaTypesReuseTarget_ = new();
  private RefClassArrayPacket refClassArrayReuseTarget_ = new();
  private SchemaBinaryReader? pooledReader_;
  private SchemaBinaryWriter? pooledWriter_;
  private SchemaTextReader? pooledTextReader_;

  public enum BenchMode : ushort { None = 0, Normal = 1, Fast = 2, Max = 3 }

  [BitFieldSchema(IntegerType.UInt16)]
  [BigEndian]
  public partial struct BenchBitFlags : IBinaryConvertible {
    [Bits(1)]
    public partial bool Enabled { get; set; }
    [Bits(7)]
    public partial byte Channel { get; set; }
    [Bits(8)]
    public partial byte Priority { get; set; }
  }

  [BinarySchema]
  [AlignEnd(4)]
  public partial class AlignedEnumBitFieldPacket : IBinaryConvertible {
    [RPosition]
    public long Pos { get; set; }

    public byte Header { get; set; }

    [AlignStart(4)]
    [ElementCount(IntegerType.Int32)]
    [IntegerFormat(IntegerType.UInt16)]
    public BenchMode[] Modes { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    [IntegerFormat(IntegerType.Byte)]
    public bool[] Flags { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    public BenchBitFlags[] BitFields { get; set; } = [];
  }

  [BinarySchema]
  public readonly partial record struct StaticBenchItem(
      uint Id,
      ushort Tag,
      BenchBitFlags Flags) : IBinaryConvertible<StaticBenchItem>;

  private byte[] alignedEnumBitFieldBytes_ = [];
  private AlignedEnumBitFieldPacket alignedEnumBitFieldTarget_ = new();
  private byte[] staticRecordsBytes_ = [];
  private StaticBenchItem[] staticRecordsDst_ = new StaticBenchItem[N_ITEMS_];

  [BinarySchema]
  public sealed partial class FloatArrayPacket : IBinaryConvertible {
    [ElementCount(IntegerType.Int32)]
    public float[] Values { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class RefElement : IBinaryConvertible {
    public int A { get; set; }
    public float B { get; set; }
  }

  [BinarySchema]
  public sealed partial class RefClassArrayPacket : IBinaryConvertible {
    [ElementCount(IntegerType.Int32)]
    public RefElement[] Items { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    public List<RefElement> ListItems { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class PointersPacket : IBinaryConvertible {
    [ElementCount(IntegerType.Int32)]
    [PointersToElements(IntegerType.UInt32)]
    public RefElement[] Items { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class Vertex3 : IBinaryConvertible {
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
  }

  [BinarySchema]
  public sealed partial class VertexMeshPacket : IBinaryConvertible {
    [ElementCount(IntegerType.Int32)]
    public Vertex3[] Vertices { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class SchemaTypesPacket : IBinaryConvertible {
    [ElementCount(IntegerType.Int32)]
    public Matrix3x4[] Matrices { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    public Rgba32[] Colors { get; set; } = [];

    [ElementCount(IntegerType.Int32)]
    public Vector3i[] Indices { get; set; } = [];
  }

  [BinarySchema]
  [Magic("MESH")]
  public sealed partial class MagicMeshPacket : IBinaryConvertible {
    [WSizeOfMember(nameof(Data))]
    public uint Size { get; set; }

    [RScopedSize(nameof(Size))]
    public VertexMeshPacket Data { get; set; } = new();
  }

  [BinarySchema]
  [Chunks(Align = 4, EndTag = "END ", EndTagIncludesSize = true)]
  public sealed partial class ChunkedDocument : IBinaryConvertible {
    [ChunkCase("HEAD")]
    public partial Vertex3? Header { get; }

    [ChunkCase("DATA")]
    public partial IReadOnlyList<RefElement> Items { get; }
  }

  private sealed unsafe class PinnedByteMemoryManager(byte[] source)
      : MemoryManager<byte> {
    private readonly System.Runtime.InteropServices.GCHandle handle_ =
        System.Runtime.InteropServices.GCHandle.Alloc(
            source,
            System.Runtime.InteropServices.GCHandleType.Pinned);
    private readonly int length_ = source.Length;

    public override Span<byte> GetSpan()
      => new((void*) this.handle_.AddrOfPinnedObject(), this.length_);

    public override MemoryHandle Pin(int elementIndex = 0)
      => new((void*) (this.handle_.AddrOfPinnedObject() + elementIndex));

    public override void Unpin() { }

    protected override void Dispose(bool disposing) {
      if (this.handle_.IsAllocated) {
        this.handle_.Free();
      }
    }
  }

  [GlobalSetup]
  public void Setup() {
    {
      using var bw = new SchemaBinaryWriter(Endianness.BigEndian);
      for (var i = 0; i < N_SCALARS_; ++i) {
        bw.WriteSingle(i * 0.5f);
      }
      var ms = new MemoryStream();
      bw.CompleteAndCopyTo(ms);
      this.scalarBytes_ = ms.ToArray();
    }

    {
      using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
      for (var i = 0; i < N_SCALARS_; ++i) {
        bw.WriteByte((byte) (i & 0xFF));
      }
      for (var i = 0; i < N_SCALARS_; ++i) {
        bw.WriteInt24(i);
      }
      for (var i = 0; i < N_SCALARS_; ++i) {
        bw.WriteHalf(i * 0.25f);
      }
      var ms = new MemoryStream();
      bw.CompleteAndCopyTo(ms);
      this.specialBytes_ = ms.ToArray();
    }

    {
      this.expectedNodeNames_ = new string[64];
      using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
      for (var i = 0; i < 64; ++i) {
        var name = $"asset_node_{i:D4}_mesh_data";
        this.expectedNodeNames_[i] = name;
        bw.WriteNullTerminatedString(name);
      }
      var ms = new MemoryStream();
      bw.CompleteAndCopyTo(ms);
      this.stringBytes_ = ms.ToArray();
    }

    {
      using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
      for (var i = 0; i < 64; ++i) {
        bw.WriteStringWithExactCharCount($"slot_{i:D2}", 16);
      }
      var ms = new MemoryStream();
      bw.CompleteAndCopyTo(ms);
      this.fixedStringBytes_ = ms.ToArray();
    }

    {
      var packet = new FloatArrayPacket { Values = new float[N_SCALARS_] };
      for (var i = 0; i < N_SCALARS_; ++i) {
        packet.Values[i] = i;
      }
      this.floatArrayToWrite_ = packet;
      this.floatArrayPacketBytes_ = Serialize_(packet);
    }

    {
      var items = new RefElement[N_ITEMS_];
      var listItems = new List<RefElement>(N_ITEMS_);
      for (var i = 0; i < N_ITEMS_; ++i) {
        items[i] = new RefElement { A = i, B = i * 1.5f };
        listItems.Add(new RefElement { A = i, B = i * 1.5f });
      }
      this.refClassArrayToWrite_ = new RefClassArrayPacket {
          Items = items,
          ListItems = listItems,
      };
      this.refClassArrayPacketBytes_ = Serialize_(this.refClassArrayToWrite_);
      this.pointersPacketBytes_ = Serialize_(new PointersPacket {
          Items = items,
      });
    }

    {
      var verts = new Vertex3[N_VERTICES_];
      for (var i = 0; i < N_VERTICES_; ++i) {
        verts[i] = new Vertex3 { X = i, Y = i + 1, Z = i + 2 };
      }
      this.meshToWrite_ = new VertexMeshPacket { Vertices = verts };
    }

    {
      var sb = new StringBuilder();
      for (var i = 0; i < N_SCALARS_; ++i) {
        if (i > 0) {
          sb.Append(' ');
        }
        sb.Append((i * 0.25f).ToString(System.Globalization.CultureInfo.InvariantCulture));
      }
      sb.Append('\n');
      this.textSinglesPayload_ = sb.ToString();
    }

    {
      var matrices = new Matrix3x4[N_VERTICES_];
      var colors = new Rgba32[N_VERTICES_];
      var indices = new Vector3i[N_VERTICES_];
      for (var i = 0; i < N_VERTICES_; ++i) {
        matrices[i] = Matrix3x4.Identity;
        colors[i] = new Rgba32((byte) i, (byte) (i >> 1), (byte) (i >> 2), 255);
        indices[i] = new Vector3i(i, i + 1, i + 2);
      }
      this.schemaTypesToWrite_ = new SchemaTypesPacket {
          Matrices = matrices,
          Colors = colors,
          Indices = indices,
      };
      this.schemaTypesPacketBytes_ = Serialize_(this.schemaTypesToWrite_);
    SchemaSerializer.DeserializeInto(
        this.schemaTypesPacketBytes_.AsSpan(),
        this.schemaTypesReuseTarget_,
        Endianness.LittleEndian);
    SchemaSerializer.DeserializeInto(
        this.refClassArrayPacketBytes_.AsSpan(),
        this.refClassArrayReuseTarget_,
        Endianness.LittleEndian);
    this.pooledReader_ = new SchemaBinaryReader(
        this.floatArrayPacketBytes_,
        Endianness.LittleEndian);
    this.pooledWriter_ = new SchemaBinaryWriter(Endianness.LittleEndian);
    this.pooledTextReader_ = new SchemaTextReader(this.textSinglesPayload_);
    }

    {
      var doc = new ChunkedDocument();
      doc.SetHeader(new Vertex3 { X = 1, Y = 2, Z = 3 });
      for (var i = 0; i < 64; ++i) {
        doc.AddItems(new RefElement { A = i, B = i * 0.5f });
      }
      this.chunksDocToWrite_ = doc;
      this.chunksDocBytes_ = Serialize_(doc);
    }

    {
      this.magicChunkToWrite_ = new MagicMeshPacket {
          Data = this.meshToWrite_,
      };
      this.magicChunkBytes_ = Serialize_(this.magicChunkToWrite_);
    }

    {
      this.nonArrayMemoryOwner_ = new PinnedByteMemoryManager(
          this.floatArrayPacketBytes_);
      this.nonArrayFloatPacketMemory_ = this.nonArrayMemoryOwner_.Memory;

      using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
      for (var i = 0; i < 64; ++i) {
        bw.WriteInt32(i);
        bw.WriteULeb128((ulong) (i * 100));
        bw.WriteNullTerminatedString($"entry_{i:D2}");
      }
      this.nonArrayMixedMemoryOwner_ = new PinnedByteMemoryManager(bw.ToArray());
      this.nonArrayMixedMemory_ = this.nonArrayMixedMemoryOwner_.Memory;
    }

    {
      var aligned = new AlignedEnumBitFieldPacket {
          Header = 7,
          Modes = new BenchMode[N_ITEMS_],
          Flags = new bool[N_ITEMS_],
          BitFields = new BenchBitFlags[N_ITEMS_],
      };
      for (var i = 0; i < N_ITEMS_; ++i) {
        aligned.Modes[i] = (BenchMode) (i & 3);
        aligned.Flags[i] = (i & 1) == 0;
        aligned.BitFields[i] = new BenchBitFlags {
            Enabled = (i & 1) == 0,
            Channel = (byte) (i & 0x7F),
            Priority = (byte) i,
        };
      }
      this.alignedEnumBitFieldBytes_ = SchemaSerializer.ToArray(aligned, Endianness.LittleEndian);

      using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
      for (var i = 0; i < N_ITEMS_; ++i) {
        bw.WriteValue(new StaticBenchItem(
            (uint) i,
            (ushort) (i * 3),
            aligned.BitFields[i]));
      }
      this.staticRecordsBytes_ = bw.ToArray();
    }
  }

  [GlobalCleanup]
  public void Cleanup() {
    ((IDisposable?) this.nonArrayMemoryOwner_)?.Dispose();
    this.nonArrayMemoryOwner_ = null;
    ((IDisposable?) this.nonArrayMixedMemoryOwner_)?.Dispose();
    this.nonArrayMixedMemoryOwner_ = null;
    this.pooledReader_?.Dispose();
    this.pooledWriter_?.Dispose();
    this.pooledTextReader_?.Dispose();
  }

  private static byte[] Serialize_<T>(T value) where T : IBinarySerializable {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    value.Write(bw);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    return ms.ToArray();
  }

  [Benchmark]
  public float ReadSinglesSeparately_ByteArray() {
    using var br = new SchemaBinaryReader(this.scalarBytes_, Endianness.BigEndian);
    float sum = 0;
    for (var i = 0; i < N_SCALARS_; ++i) {
      sum += br.ReadSingle();
    }
    return sum;
  }

  [Benchmark]
  public float ReadSinglesBulk_ByteArray() {
    using var br = new SchemaBinaryReader(this.scalarBytes_, Endianness.BigEndian);
    br.ReadSingles(this.floatDst_);
    return this.floatDst_[0];
  }

  [Benchmark]
  public float ReadSpecialNumbers() {
    using var br = new SchemaBinaryReader(this.specialBytes_, Endianness.LittleEndian);
    br.ReadUNorm8s(this.floatDst_);
    br.ReadInt24s(this.int24Dst_);
    br.ReadHalves(this.floatDst_);
    return this.floatDst_[0] + this.int24Dst_[0];
  }

  [Benchmark]
  public int ReadAndAssertStrings() {
    using var br = new SchemaBinaryReader(this.stringBytes_, Endianness.LittleEndian);
    var totalLen = 0;
    for (var i = 0; i < 64; ++i) {
      totalLen += br.ReadNullTerminatedString().Length;
    }

    using var brAssert = new SchemaBinaryReader(this.stringBytes_, Endianness.LittleEndian);
    for (var i = 0; i < 64; ++i) {
      brAssert.AssertNullTerminatedString(this.expectedNodeNames_[i]);
    }

    using var brFixed = new SchemaBinaryReader(this.fixedStringBytes_, Endianness.LittleEndian);
    for (var i = 0; i < 64; ++i) {
      totalLen += brFixed.ReadString(16).Length;
    }
    return totalLen;
  }

  [Benchmark]
  public int ReadBinarySchemaSequences() {
    using var br1 = new SchemaBinaryReader(this.floatArrayPacketBytes_, Endianness.LittleEndian);
    var floats = br1.ReadNew<FloatArrayPacket>();

    using var br2 = new SchemaBinaryReader(this.refClassArrayPacketBytes_, Endianness.LittleEndian);
    var refs = br2.ReadNew<RefClassArrayPacket>();

    using var br3 = new SchemaBinaryReader(this.pointersPacketBytes_, Endianness.LittleEndian);
    var ptrs = br3.ReadNew<PointersPacket>();

    return floats.Values.Length + refs.Items.Length + ptrs.Items.Length;
  }

  [Benchmark]
  public long WriteBinarySchemaVertices() {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    this.meshToWrite_.Write(bw);
    using var ms = new MemoryStream(N_VERTICES_ * 12 + 16);
    bw.CompleteAndCopyTo(ms);
    return ms.Length;
  }

  [Benchmark]
  public float ReadTextSinglesArray() {
    using var tr = new SchemaTextReader(this.textSinglesPayload_);
    var values = tr.ReadSingles(" ", "\n");
    return values[0];
  }

  [Benchmark]
  public int ReadSchemaTypesArray() {
    using var br = new SchemaBinaryReader(
        this.schemaTypesPacketBytes_,
        Endianness.LittleEndian);
    var packet = br.ReadNew<SchemaTypesPacket>();
    return packet.Matrices.Length + packet.Colors.Length + packet.Indices.Length;
  }

  [Benchmark]
  public long WriteSchemaTypesArray() {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    this.schemaTypesToWrite_.Write(bw);
    using var ms = new MemoryStream(this.schemaTypesPacketBytes_.Length);
    bw.CompleteAndCopyTo(ms);
    return ms.Length;
  }

  [Benchmark]
  public int ReadChunksAndMagicChunk() {
    using var brDoc = new SchemaBinaryReader(
        this.chunksDocBytes_,
        Endianness.LittleEndian);
    var doc = brDoc.ReadNew<ChunkedDocument>();

    using var brMagic = new SchemaBinaryReader(
        this.magicChunkBytes_,
        Endianness.LittleEndian);
    var magic = new MagicMeshPacket();
    magic.Read(brMagic);

    return doc.Items.Count + magic.Data.Vertices.Length;
  }

  [Benchmark]
  public long WriteChunksAndMagicChunk() {
    using var bwDoc = new SchemaBinaryWriter(Endianness.LittleEndian);
    this.chunksDocToWrite_.Write(bwDoc);
    using var msDoc = new MemoryStream(this.chunksDocBytes_.Length);
    bwDoc.CompleteAndCopyTo(msDoc);

    using var bwMagic = new SchemaBinaryWriter(Endianness.LittleEndian);
    this.magicChunkToWrite_.Write(bwMagic);
    using var msMagic = new MemoryStream(this.magicChunkBytes_.Length);
    bwMagic.CompleteAndCopyTo(msMagic);

    return msDoc.Length + msMagic.Length;
  }

  [Benchmark]
  public int ReadNonArrayMemoryAndMemoryStream() {
    using var brMem = new SchemaBinaryReader(
        this.nonArrayFloatPacketMemory_,
        Endianness.LittleEndian);
    var fromMem = brMem.ReadNew<FloatArrayPacket>();

    using var ms = new MemoryStream(
        this.floatArrayPacketBytes_,
        writable: false);
    using var brMs = new SchemaBinaryReader(ms, Endianness.LittleEndian);
    var fromMs = brMs.ReadNew<FloatArrayPacket>();

    return fromMem.Values.Length + fromMs.Values.Length;
  }

  [Benchmark]
  public long WriteTextIndentedStream() {
    using var ms = new MemoryStream(8192);
    var writer = new IndentedStreamWriter(ms, 2);
    for (var i = 0; i < 128; ++i) {
      writer.WriteString("node_item");
      writer.EnterBlockAndIndent();
      writer.WriteString("value = 123.456");
      writer.ExitBlockAndOutdent();
      writer.WriteChar('\n');
    }
    return ms.Length;
  }

#if NET8_0_OR_GREATER
  [Benchmark]
  public int SpanDeserializeRefClassArray() {
    var val = SchemaSerializer.Deserialize<RefClassArrayPacket>(
        this.refClassArrayPacketBytes_.AsSpan(),
        Endianness.LittleEndian);
    return val.Items.Length + val.ListItems.Count;
  }

  [Benchmark]
  public long SpanToArrayRefClassArray() {
    return SchemaSerializer.ToArray(
        this.refClassArrayToWrite_,
        Endianness.LittleEndian).Length;
  }

  [Benchmark]
  public int SpanDeserializeSchemaTypes() {
    var val = SchemaSerializer.Deserialize<SchemaTypesPacket>(
        this.schemaTypesPacketBytes_.AsSpan(),
        Endianness.LittleEndian);
    return val.Matrices.Length + val.Colors.Length + val.Indices.Length;
  }

  [Benchmark]
  public long SpanToArraySchemaTypes() {
    return SchemaSerializer.ToArray(
        this.schemaTypesToWrite_,
        Endianness.LittleEndian).Length;
  }

  [Benchmark]
  public int SpanDeserializeIntoSchemaTypes() {
    SchemaSerializer.DeserializeInto(
        this.schemaTypesPacketBytes_.AsSpan(),
        this.schemaTypesReuseTarget_,
        Endianness.LittleEndian);
    return this.schemaTypesReuseTarget_.Matrices.Length +
           this.schemaTypesReuseTarget_.Colors.Length +
           this.schemaTypesReuseTarget_.Indices.Length;
  }

  [Benchmark]
  public int SpanDeserializeIntoRefClassArray() {
    SchemaSerializer.DeserializeInto(
        this.refClassArrayPacketBytes_.AsSpan(),
        this.refClassArrayReuseTarget_,
        Endianness.LittleEndian);
    this.pooledReader_ = new SchemaBinaryReader(
        this.floatArrayPacketBytes_,
        Endianness.LittleEndian);
    this.pooledWriter_ = new SchemaBinaryWriter(Endianness.LittleEndian);
    this.pooledTextReader_ = new SchemaTextReader(this.textSinglesPayload_);
    return this.refClassArrayReuseTarget_.Items.Length +
           this.refClassArrayReuseTarget_.ListItems.Count;
  }

  [Benchmark]
  public int SpanDeserializeFloatArray() {
    var val = SchemaSerializer.Deserialize<FloatArrayPacket>(
        this.floatArrayPacketBytes_.AsSpan(),
        Endianness.LittleEndian);
    return val.Values.Length;
  }
#endif

  [Benchmark]
  public long WriteBinarySchemaVertices_Reset() {
    var bw = this.pooledWriter_!;
    bw.Reset(Endianness.LittleEndian);
    this.meshToWrite_.Write(bw);
    return bw.ToArray().Length;
  }

  [Benchmark]
  public float ReadSinglesBulk_ByteArray_Reset() {
    var br = this.pooledReader_!;
    br.Reset(this.scalarBytes_, Endianness.BigEndian);
    br.ReadSingles(this.floatDst_);
    return this.floatDst_[0];
  }

  [Benchmark]
  public int ReadNonArrayMemoryStringsVarintsPeeks() {
    var br = this.pooledReader_!;
    br.Reset(this.nonArrayMixedMemory_, Endianness.LittleEndian);
    var sum = 0;
    for (var i = 0; i < 64; ++i) {
      sum += br.PeekInt32();
      sum += br.ReadInt32();
      sum += (int) br.ReadULeb128();
      sum += br.ReadNullTerminatedString().Length;
    }
    return sum;
  }

  [Benchmark]
  public long WriteDeferredQueuesVarintsAndStrings() {
    var bw = this.pooledWriter_!;
    bw.Reset(Endianness.LittleEndian);
    bw.PushDeferredScope("items");
    for (var i = 0; i < 64; ++i) {
      bw.DeferTo(
          "items",
          i,
          static (w, idx) => {
            w.WriteULeb128((ulong) (idx * 1234));
            w.WriteStringWithExactByteCount(TextEncoding.Ascii, "item_name", 12);
          });
    }
    bw.PopAndEmitDeferredScope("items");
    return bw.ToArray().Length;
  }

  [Benchmark]
  public float ReadTextSinglesArray_Reset() {
    var tr = this.pooledTextReader_!;
    tr.Reset(this.textSinglesPayload_);
    var values = tr.ReadSingles(" ", "\n");
    return values[0];
  }

  [Benchmark]
  public int SpanDeserializeAlignedEnumsAndBitFields() {
    SchemaSerializer.DeserializeInto(
        this.alignedEnumBitFieldBytes_.AsSpan(),
        this.alignedEnumBitFieldTarget_,
        Endianness.LittleEndian);
    return this.alignedEnumBitFieldTarget_.Modes.Length +
           this.alignedEnumBitFieldTarget_.BitFields.Length;
  }

  [Benchmark]
  public uint ReadStaticRecordsSpan() {
    var br = this.pooledReader_!;
    br.Reset(this.staticRecordsBytes_, Endianness.LittleEndian);
    br.ReadNewsStatic<StaticBenchItem>(this.staticRecordsDst_);
    return this.staticRecordsDst_[0].Id;
  }
}

