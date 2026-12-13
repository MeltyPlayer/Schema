using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using BenchmarkDotNet.Attributes;

using schema.binary;
using schema.binary.attributes;
using schema.text.reader;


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

  private VertexMeshPacket meshToWrite_ = new();

  [BinarySchema]
  public sealed partial class FloatArrayPacket : IBinaryConvertible {
    [ElementCount(SchemaIntegerType.Int32)]
    public float[] Values { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class RefElement : IBinaryConvertible {
    public int A { get; set; }
    public float B { get; set; }
  }

  [BinarySchema]
  public sealed partial class RefClassArrayPacket : IBinaryConvertible {
    [ElementCount(SchemaIntegerType.Int32)]
    public RefElement[] Items { get; set; } = [];

    [ElementCount(SchemaIntegerType.Int32)]
    public List<RefElement> ListItems { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class PointersPacket : IBinaryConvertible {
    [ElementCount(SchemaIntegerType.Int32)]
    [PointersToElements(SchemaIntegerType.UInt32)]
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
    [ElementCount(SchemaIntegerType.Int32)]
    public Vertex3[] Vertices { get; set; } = [];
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
      using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
      for (var i = 0; i < 64; ++i) {
        bw.WriteNullTerminatedString($"asset_node_{i:D4}_mesh_data");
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
      this.floatArrayPacketBytes_ = Serialize_(packet);
    }

    {
      var items = new RefElement[N_ITEMS_];
      var listItems = new List<RefElement>(N_ITEMS_);
      for (var i = 0; i < N_ITEMS_; ++i) {
        items[i] = new RefElement { A = i, B = i * 1.5f };
        listItems.Add(new RefElement { A = i, B = i * 1.5f });
      }
      this.refClassArrayPacketBytes_ = Serialize_(new RefClassArrayPacket {
          Items = items,
          ListItems = listItems,
      });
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
      brAssert.AssertNullTerminatedString($"asset_node_{i:D4}_mesh_data");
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
}

