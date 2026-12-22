using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.util.asserts;

namespace build;

public partial class ExtensionFeaturesBuildTests {
  public sealed class Xor5ATransform : IStreamTransform {
    public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded) {
      var dst = decoded.GetSpan(encoded.Length);
      for (var i = 0; i < encoded.Length; ++i) {
        dst[i] = (byte) (encoded[i] ^ 0x5A);
      }
      decoded.Advance(encoded.Length);
    }

    public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
      => this.Decode(decoded, encoded);
  }

  public sealed class DeflateTransform : IStreamTransform {
    public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded) {
      using var src = new MemoryStream(encoded.ToArray());
      using var deflate = new DeflateStream(src, CompressionMode.Decompress);
      while (true) {
        var span = decoded.GetSpan(4096);
        var read = deflate.Read(span);
        if (read == 0) {
          break;
        }
        decoded.Advance(read);
      }
    }

    public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded) {
      using var dst = new MemoryStream();
      using (var deflate = new DeflateStream(dst, CompressionLevel.Optimal, leaveOpen: true)) {
        deflate.Write(decoded);
      }
      if (dst.TryGetBuffer(out var seg)) {
        encoded.Write(seg);
      } else {
        encoded.Write(dst.ToArray());
      }
    }
  }

  [BinarySchema]
  public partial class InnerPayload : IBinaryConvertible {
    [WElementCountOf(nameof(Values))]
    private int count_;

    [RElementCount(nameof(count_))]
    public int[] Values { get; set; } = [];
  }

  [BinarySchema]
  public partial class CompressedMemberContainer : IBinaryConvertible {
    public uint Magic { get; set; }

    [ScopedSize(IntegerType.Int32)]
    [StreamTransform(typeof(DeflateTransform))]
    public InnerPayload Payload { get; } = new();

    public ushort Tail { get; set; }
  }

  [BinarySchema]
  [StreamTransform(typeof(Xor5ATransform))]
  public partial struct TransformedStructPacket : IBinaryConvertible {
    public ushort Header { get; set; }
    public int Value { get; set; }
  }

  [BinarySchema]
  public partial class ChecksummedRangePacket : IBinaryConvertible {
    [WChecksum(nameof(ComputeByteSum), nameof(StartHeader), EndMember = nameof(EndMarker))]
    public uint Checksum { get; set; }

    public int StartHeader { get; set; }

    [WCharCountOf(nameof(Label))]
    private byte labelLength_;

    [RCharCount(nameof(labelLength_))]
    public string Label { get; set; } = "";

    public short EndMarker { get; set; }

    private static uint ComputeByteSum(ReadOnlySpan<byte> bytes) {
      uint sum = 0;
      foreach (var b in bytes) {
        sum += b;
      }
      return sum;
    }
  }

  [BinarySchema]
  public partial class ChecksummedSingleChildPacket : IBinaryConvertible {
    public uint HeaderTag { get; set; }

    [WChecksum(nameof(ComputeXorHash), nameof(Body))]
    public ulong BodyHash { get; set; }

    public InnerPayload Body { get; } = new();

    private static ulong ComputeXorHash(ReadOnlySpan<byte> bytes) {
      ulong hash = 0x9E3779B97F4A7C15UL;
      foreach (var b in bytes) {
        hash = (hash * 1315423911UL) ^ b;
      }
      return hash;
    }
  }

  public readonly record struct RgbColor(byte R, byte G, byte B);

  public sealed class Rgb24Converter : IBinaryConverter<RgbColor> {
    public RgbColor Read(IBinaryReader br)
      => new(br.ReadByte(), br.ReadByte(), br.ReadByte());

    public void Write(IBinaryWriter bw, RgbColor value) {
      bw.WriteByte(value.R);
      bw.WriteByte(value.G);
      bw.WriteByte(value.B);
    }
  }

  [BinarySchema]
  public partial class CustomConvertedPacket : IBinaryConvertible {
    public ushort Id { get; set; }

    [BinaryConverter(typeof(Rgb24Converter))]
    public RgbColor Tint { get; set; }
  }

  [BinarySchema]
  [StructLayout(LayoutKind.Sequential, Pack = 1)]
  public partial struct PackedVertex : IBinaryConvertible {
    public float X { get; set; }
    public float Y { get; set; }
    public uint Rgba { get; set; }
  }

  [BinarySchema]
  public partial class PackedMeshChunk : IBinaryConvertible {
    [WElementCountOf(nameof(Vertices))]
    private int count_;

    [RElementCount(nameof(count_))]
    public PackedVertex[] Vertices { get; set; } = [];
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  public partial class BigEndianPackedMeshChunk : IBinaryConvertible {
    [WElementCountOf(nameof(Vertices))]
    private int count_;

    [RElementCount(nameof(count_))]
    public PackedVertex[] Vertices { get; set; } = [];
  }

  [BinarySchema]
  [Assert(nameof(AreBoundsOrdered))]
  public partial class ValidatedPacket : IBinaryConvertible {
    [ValidateRange(1, 100)]
    public int Min { get; set; }

    [Assert(nameof(IsPositive))]
    public int Max { get; set; }

    [IntegerFormat(IntegerType.Byte)]
    [WHasValue(nameof(OptionalScore))]
    private bool hasOptional_;

    [RIf(nameof(hasOptional_))]
    [ValidateRange(10, 20)]
    public byte? OptionalScore { get; set; }

    private static bool IsPositive(int value) => value > 0;
    private bool AreBoundsOrdered() => this.Min <= this.Max;
  }

  [Test]
  public async Task TestTransformMemberAndStructContainer() {
    var container = new CompressedMemberContainer {
        Magic = 0x11223344,
        Tail = 0xBEEF,
    };
    container.Payload.Values = [10, 20, 30, 40, 50, 60, 70, 80, 90, 100];
    await BinarySchemaAssert.WritesAndReadsIdentically(container);

    var structPacket = new TransformedStructPacket {
        Header = 0x1234,
        Value = 0x76543210,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(structPacket);
  }

  [Test]
  public void TestManualScopedWriteAndScopedReadSymmetry() {
    var bw = new SchemaBinaryWriter();
    bw.ScopedWrite(
        static (decoded, encoded) => {
          using var ms = new MemoryStream();
          using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true)) {
            deflate.Write(decoded);
          }
          encoded.Write(ms.ToArray());
        },
        () => {
          var targetLabel = bw.CreateLabel();
          bw.WritePointerToLabel(IntegerType.UInt32, targetLabel);
          bw.WriteUInt32(0xCAFEBABE);
          bw.MarkLabel(targetLabel);
          bw.WriteNullTerminatedString("hello deflate");
        });

    using var outMs = new MemoryStream();
    bw.CompleteAndCopyTo(outMs);

    using var compressedStream = new MemoryStream(outMs.ToArray());
    using var deflateIn = new DeflateStream(compressedStream, CompressionMode.Decompress);
    using var br = new SchemaBinaryReader(Array.Empty<byte>());
    br.ScopedRead(deflateIn, () => {
      var offset = br.ReadUInt32();
      var tag = br.ReadUInt32();
      Assert.AreEqual(8U, offset);
      Assert.AreEqual(0xCAFEBABEU, tag);
      Assert.AreEqual("hello deflate", br.ReadNullTerminatedString());
    });
  }

  [Test]
  public void TestManualStreamScopedWrite() {
    var bw = new SchemaBinaryWriter();
    using var compressed = new MemoryStream();
    using (var deflate = new DeflateStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) {
      bw.ScopedWrite(deflate, () => {
        bw.WriteUInt32(0x12345678);
        bw.WriteNullTerminatedString("stream");
      });
    }

    using var readMs = new MemoryStream(compressed.ToArray());
    using var deflateIn = new DeflateStream(readMs, CompressionMode.Decompress);
    using var br = new SchemaBinaryReader(Array.Empty<byte>());
    br.ScopedRead(deflateIn, () => {
      Assert.AreEqual(0x12345678U, br.ReadUInt32());
      Assert.AreEqual("stream", br.ReadNullTerminatedString());
    });
  }

  [Test]
  public void TestChecksumComputedValues() {
    var packet = new ChecksummedRangePacket {
        StartHeader = 0x01020304,
        Label = "ABC",
        EndMarker = 0x0506,
    };

    var bw = new SchemaBinaryWriter();
    packet.Write(bw);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();

    // Verify checksum = sum of bytes[4..end]
    uint expectedSum = 0;
    for (var i = 4; i < bytes.Length; ++i) {
      expectedSum += bytes[i];
    }

    using var br = new SchemaBinaryReader(bytes);
    var decoded = br.ReadNew<ChecksummedRangePacket>();
    Assert.AreEqual(expectedSum, decoded.Checksum);
    Assert.AreEqual(packet.StartHeader, decoded.StartHeader);
    Assert.AreEqual(packet.Label, decoded.Label);
    Assert.AreEqual(packet.EndMarker, decoded.EndMarker);

    var childSigned = new ChecksummedSingleChildPacket { HeaderTag = 0x44415441 };
    childSigned.Body.Values = [1, 2, 3, 4];
    var bw2 = new SchemaBinaryWriter();
    childSigned.Write(bw2);
    using var ms2 = new MemoryStream();
    bw2.CompleteAndCopyTo(ms2);
    var bytes2 = ms2.ToArray();

    using var br2 = new SchemaBinaryReader(bytes2);
    var decoded2 = br2.ReadNew<ChecksummedSingleChildPacket>();
    ulong expectedHash = 0x9E3779B97F4A7C15UL;
    for (var i = 12; i < bytes2.Length; ++i) {
      expectedHash = (expectedHash * 1315423911UL) ^ bytes2[i];
    }
    Assert.AreEqual(expectedHash, decoded2.BodyHash);
    CollectionAssert.AreEqual(childSigned.Body.Values, decoded2.Body.Values);
  }

  [Test]
  public async Task TestBinaryConverterRoundTrip() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new CustomConvertedPacket {
            Id = 42,
            Tint = new RgbColor(12, 34, 56),
        });
  }

  [Test]
  public async Task TestPackedStructAndArraysInBothEndiannesses() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new PackedVertex { X = 1.5f, Y = -2.25f, Rgba = 0x11223344U });

    var mesh = new PackedMeshChunk {
        Vertices = [
            new PackedVertex { X = 1, Y = 2, Rgba = 3 },
            new PackedVertex { X = 4.5f, Y = -5.5f, Rgba = 0xAABBCCDDU },
        ],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(mesh);

    var beMesh = new BigEndianPackedMeshChunk {
        Vertices = [
            new PackedVertex { X = 1, Y = 2, Rgba = 3 },
            new PackedVertex { X = 4.5f, Y = -5.5f, Rgba = 0xAABBCCDDU },
        ],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(beMesh);
  }

  [Test]
  public async Task TestValidationRangeAndAssertOnReadAndWrite() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new ValidatedPacket {
            Min = 10,
            Max = 50,
            OptionalScore = null,
        });

    await BinarySchemaAssert.WritesAndReadsIdentically(
        new ValidatedPacket {
            Min = 10,
            Max = 50,
            OptionalScore = 15,
        });

    // Write violation (Min out of range)
    var badRangeWrite = new ValidatedPacket { Min = 200, Max = 300 };
    Assert.Throws<Asserts.AssertionException>(
        () => badRangeWrite.Write(new SchemaBinaryWriter()));

    // Write violation (container [Assert] fails: Min > Max)
    var badContainerWrite = new ValidatedPacket { Min = 50, Max = 10 };
    Assert.Throws<Asserts.AssertionException>(
        () => badContainerWrite.Write(new SchemaBinaryWriter()));

    // Read violation (Max <= 0 violates member [Assert])
    var badBytes = new byte[9];
    Array.Copy(BitConverter.GetBytes(5), 0, badBytes, 0, 4);
    Array.Copy(BitConverter.GetBytes(0), 0, badBytes, 4, 4);
    badBytes[8] = 0;
    using var br = new SchemaBinaryReader(badBytes);
    Assert.Throws<Asserts.AssertionException>(() => br.ReadNew<ValidatedPacket>());
  }

  [BinarySchema]
  [StreamTransform<Xor5ATransform>]
  public partial struct GenericTransformedPacket : IBinaryConvertible {
    public GenericTransformedPacket() { }

    [BinaryConverter<Rgb24Converter>]
    public RgbColor Tint { get; set; }

    [ScopedSize<ushort>]
    [StreamTransform<Xor5ATransform>]
    public InnerPayload Inner { get; } = new();
  }

  [Test]
  public async Task TestGenericTransformAndBinaryConverterRoundTrip() {
    var src = new GenericTransformedPacket {
        Tint = new RgbColor(10, 20, 30),
    };
    src.Inner.Values = [100, 200, 300];
    await BinarySchemaAssert.WritesAndReadsIdentically(src);
  }

  [BinarySchema]
  public partial class AlignedPaddedTransformedPacket : IBinaryConvertible {
    public byte LeadByte { get; set; }

    [AlignStart(4)]
    [PadStart(1, FillByte = 0xAA)]
    [ScopedSize<byte>]
    [StreamTransform<Xor5ATransform>]
    [PadEnd(1, FillByte = 0xBB)]
    [AlignEnd(4)]
    public InnerPayload Payload { get; } = new();

    public uint TrailingTag { get; set; }
  }

  [Test]
  public async Task TestTransformMemberOuterAlignAndPadOrder() {
    var src = new AlignedPaddedTransformedPacket {
        LeadByte = 0x11,
        TrailingTag = 0x22334455,
    };
    src.Payload.Values = [0x01020304];

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();

    // Expected outer layout (total 20 bytes):
    // 0: LeadByte (0x11), 1..3: AlignStart(4) zeros, 4: PadStart(1, 0xAA),
    // 5: ScopedSize<byte> = 8,
    // 6..13: Xor5A encoded InnerPayload (8 bytes),
    // 14: PadEnd(1, 0xBB), 15: AlignEnd(4) zero, 16..19: TrailingTag
    Assert.AreEqual(0xAA, bytes[4]);
    Assert.AreEqual(8, bytes[5]);
    Assert.AreEqual((byte) (1 ^ 0x5A), bytes[6]);
    Assert.AreEqual(0xBB, bytes[14]);
    Assert.AreEqual(20, bytes.Length);

    await BinarySchemaAssert.WritesAndReadsIdentically(src);
  }

  public sealed class XorKeyTransform([InjectFromContext] byte key) : IStreamTransform {
    public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded) {
      var dst = decoded.GetSpan(encoded.Length);
      for (var i = 0; i < encoded.Length; ++i) {
        dst[i] = (byte) (encoded[i] ^ key);
      }
      decoded.Advance(encoded.Length);
    }

    public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
      => this.Decode(decoded, encoded);
  }

  public readonly struct ScaledBiasConverter(
      [InjectFromContext] int scale,
      [InjectFromContext("Bias")] int bias) : IBinaryConverter<int> {
    public int Read(IBinaryReader br) => (br.ReadInt32() * scale) + bias;
    public void Write(IBinaryWriter bw, int value) => bw.WriteInt32((value - bias) / scale);
  }

  [BinarySchema]
  public partial class DynamicTxAndDiHost : IBinaryConvertible {
    [ProvideToContext]
    public byte XorKey { get; set; }

    [ProvideToContext]
    public int Scale { get; set; }

    [ProvideToContext("Bias")]
    public int Bias { get; set; }

    public byte SelectMode { get; set; }

    [ScopedSize<byte>]
    [StreamTransform<XorKeyTransform>]
    public InnerPayload DiTransformed { get; } = new();

    [ScopedSize<byte>]
    [SelectStreamTransform(nameof(ResolveTransform_))]
    public InnerPayload SelectedPayload { get; } = new();

    [BinaryConverter<ScaledBiasConverter>]
    public int ScaledValue { get; set; }

    private IStreamTransform? ResolveTransform_()
      => this.SelectMode == 1 ? new Xor5ATransform() : null;
  }

  [Test]
  public async Task TestDiTransformSelectTransformAndDiConverterRoundTrips() {
    var active = new DynamicTxAndDiHost {
        XorKey = 0x3C,
        Scale = 4,
        Bias = 7,
        SelectMode = 1,
        ScaledValue = 47,
    };
    active.DiTransformed.Values = [11, 22, 33];
    active.SelectedPayload.Values = [99, 100];
    await BinarySchemaAssert.WritesAndReadsIdentically(active);

    var rawPassThrough = new DynamicTxAndDiHost {
        XorKey = 0x1F,
        Scale = 2,
        Bias = -3,
        SelectMode = 0,
        ScaledValue = 19,
    };
    rawPassThrough.DiTransformed.Values = [5];
    rawPassThrough.SelectedPayload.Values = [1, 2, 3];
    await BinarySchemaAssert.WritesAndReadsIdentically(rawPassThrough);
  }

  public enum SwitchDiKind : byte {
    PLAIN = 1,
  }

  [BinarySchema]
  public partial class DiMutableUv : IBinaryConvertible, IChildOf<DiContainerParent>, IIndexed {
    [schema.binary.attributes.Ignore]
    private readonly float scale_;

    public DiMutableUv([InjectFromContext] float scale) {
      this.scale_ = scale;
    }

    [schema.binary.attributes.Ignore]
    public DiContainerParent Parent { get; set; } = null!;

    [schema.binary.attributes.Ignore]
    public int Index { get; set; }

    public short RawU { get; set; }
    public short RawV { get; set; }

    [schema.binary.attributes.Ignore]
    public float ScaledU => this.RawU * this.scale_;
  }

  [BinarySchema]
  public partial class DiMutableSoaElem : IBinaryConvertible {
    [schema.binary.attributes.Ignore]
    private readonly int mult_;

    public DiMutableSoaElem([InjectFromContext("SoaMult")] int mult) {
      this.mult_ = mult;
    }

    public int BaseVal { get; set; }

    [schema.binary.attributes.Ignore]
    public int Computed => this.BaseVal * this.mult_;
  }

  [BinarySchema]
  public partial record DiPositionalRecord(
      ushort Id,
      [InjectFromContext] float Scale,
      [InjectFromContext("Bias")] int? OptionalBias) : IBinaryConvertible<DiPositionalRecord>;

  [BinarySchema]
  [WEmitDeferredAtEnd("Ptrs")]
  public partial class DiContainerParent : IBinaryConvertible {
    [ProvideToContext]
    public float Scale { get; set; }

    [ProvideToContext("SoaMult")]
    public int SoaMult { get; set; }

    public DiMutableUv SingleChild { get; set; } = null!;

    [ElementCount(2)]
    public DiMutableUv[] ChildArray { get; set; } = [];

    [ElementCount(2)]
    public List<DiMutableSoaElem> DirectList { get; set; } = [];

    [StructOfArrays]
    [ElementCount(2)]
    public DiMutableSoaElem[] SoaArray { get; set; } = [];

    [WPointerTo(nameof(PointedTarget))]
    private uint ptrOffset_;

    [RAtPointer(nameof(ptrOffset_))]
    [WDeferTo("Ptrs")]
    [SharedReference]
    public DiMutableSoaElem PointedTarget { get; set; } = null!;

    public SwitchDiKind Kind { get; set; }

    [SwitchOn(nameof(Kind))]
    [SwitchCase(SwitchDiKind.PLAIN, typeof(DiMutableSoaElem))]
    public IBinaryConvertible SwitchPayload { get; set; } = null!;

    public DiPositionalRecord RecordMember { get; set; } = default!;
  }

  [Test]
  public async Task TestDiContainerRecordMutableAndSoaRoundTrip() {
    var src = new DiContainerParent {
        Scale = 0.25f,
        SoaMult = 10,
        SingleChild = new DiMutableUv(0.25f) { RawU = 40, RawV = -8 },
        ChildArray = [
            new DiMutableUv(0.25f) { RawU = 10, RawV = 20 },
            new DiMutableUv(0.25f) { RawU = 30, RawV = 40 },
        ],
        DirectList = [
            new DiMutableSoaElem(10) { BaseVal = 3 },
            new DiMutableSoaElem(10) { BaseVal = 7 },
        ],
        SoaArray = [
            new DiMutableSoaElem(10) { BaseVal = 11 },
            new DiMutableSoaElem(10) { BaseVal = 13 },
        ],
        PointedTarget = new DiMutableSoaElem(10) { BaseVal = 77 },
        Kind = SwitchDiKind.PLAIN,
        SwitchPayload = new DiMutableSoaElem(10) { BaseVal = 88 },
        RecordMember = new DiPositionalRecord(42, 0.25f, null),
    };

    var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);

    ms.Position = 0;
    using var br = new SchemaBinaryReader(ms, Endianness.LittleEndian);
    var dst = DiContainerParent.ReadNew(br);

    Assert.AreEqual(10f, dst.SingleChild.ScaledU);
    Assert.AreEqual(1, dst.ChildArray[1].Index);
    Assert.AreSame(dst, dst.ChildArray[1].Parent);
    Assert.AreEqual(70, dst.DirectList[1].Computed);
    Assert.AreEqual(130, dst.SoaArray[1].Computed);
    Assert.AreEqual(770, dst.PointedTarget.Computed);
    Assert.AreEqual(880, ((DiMutableSoaElem) dst.SwitchPayload).Computed);
    Assert.AreEqual((ushort) 42, dst.RecordMember.Id);
    Assert.AreEqual(0.25f, dst.RecordMember.Scale);
    Assert.IsNull(dst.RecordMember.OptionalBias);

    await BinarySchemaAssert.WritesAndReadsIdentically(src, assertExactLength: false);
    var dstBw = new SchemaBinaryWriter(Endianness.LittleEndian);
    dst.Write(dstBw);
    using var dstMs = new MemoryStream();
    dstBw.CompleteAndCopyTo(dstMs);
    CollectionAssert.AreEqual(ms.ToArray(), dstMs.ToArray());
  }
}

