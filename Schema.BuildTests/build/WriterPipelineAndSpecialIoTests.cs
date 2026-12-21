using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.util.asserts;

namespace build;

internal partial class WriterPipelineAndSpecialIoTests {
  [BinarySchema]
  [TrackMemberScopes]
  public partial class LargeSiblingScopePacket : IBinaryConvertible {
    public uint M01 { get; set; } = 1;
    public uint M02 { get; set; } = 2;
    public uint M03 { get; set; } = 3;
    public uint M04 { get; set; } = 4;
    public uint M05 { get; set; } = 5;
    public uint M06 { get; set; } = 6;
    public uint M07 { get; set; } = 7;
    public uint M08 { get; set; } = 8;
    public uint M09 { get; set; } = 9;
    public uint M10 { get; set; } = 10;
    public uint M11 { get; set; } = 11;
    public uint M12 { get; set; } = 12;

    [WPointerTo(nameof(M12))]
    public uint PtrToM12 { get; set; }
  }

  public sealed class SimpleStaticItem : IBinaryDeserializable<SimpleStaticItem>, IBinarySerializable {
    public uint Value { get; init; }

    public static SimpleStaticItem ReadNew(IBinaryReader br)
      => new() { Value = br.ReadUInt32() };

    public void Write(IBinaryWriter bw) => bw.WriteUInt32(this.Value);
  }

  [Test]
  public async Task TestLargeSiblingScopeTreeAndPrunedPathsRoundTrip() {
    var src = new LargeSiblingScopePacket { M12 = 0x12345678 };
    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw);
    var abw = new ArrayBufferWriter<byte>();
    bw.CompleteAndCopyTo(abw);

    using var bw2 = new SchemaBinaryWriter(Endianness.LittleEndian);
    src.Write(bw2);
    var toArrayBytes = bw2.ToArray();
    CollectionAssert.AreEqual(abw.WrittenSpan.ToArray(), toArrayBytes);

    using var br = new SchemaBinaryReader(toArrayBytes, Endianness.LittleEndian);
    var decoded = br.ReadNew<LargeSiblingScopePacket>();
    Assert.That(decoded.PtrToM12, Is.EqualTo(44u));
    Assert.That(decoded.M12, Is.EqualTo(0x12345678u));
  }

  [Test]
  public void TestWriterCompleteAndCopyToStreamValidationAndTransforms() {
    using var readOnlyMs = new MemoryStream([], writable: false);
    using var bwInvalid = new SchemaBinaryWriter();
    bwInvalid.WriteInt32(1);
    Assert.Throws<ArgumentException>(() => bwInvalid.CompleteAndCopyTo(readOnlyMs));
    Assert.Throws<ArgumentNullException>(() => bwInvalid.CompleteAndCopyTo((Stream) null!));

    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    BinaryTransformHandler xorTransform = static (input, output) => {
      var dst = output.GetSpan(input.Length);
      for (var i = 0; i < input.Length; ++i) {
        dst[i] = (byte) (input[i] ^ 0x5A);
      }
      output.Advance(input.Length);
    };

    for (var round = 0; round < 3; ++round) {
      bw.BeginTransformWrite();
      bw.WriteUInt32((uint) (0x100 + round));
      bw.EndTransformWrite(xorTransform);
    }

    bw.BeginTransformWrite();
    bw.WriteUInt32(0x9999);
    bw.AbortTransformWrite();

    var deferredRan = false;
    bw.PushDeferredScope("q");
    bw.DeferTo("q", () => {
      deferredRan = true;
      bw.WriteByte(0x7F);
    });
    bw.PopAndEmitDeferredScope("q");
    Assert.That(deferredRan, Is.True);

    var output = bw.ToArray();
    Assert.That(output.Length, Is.EqualTo(13));
    Assert.That(output[12], Is.EqualTo(0x7F));
  }

  [Test]
  public void TestComputedChecksumSingleChunkAndMultiChunkRange() {
    long SumBytes(ReadOnlySpan<byte> data) {
      long s = 0;
      for (var i = 0; i < data.Length; ++i) {
        s += data[i];
      }
      return s;
    }

    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    var smallStart = bw.CreateLabel();
    var smallEnd = bw.CreateLabel();
    bw.WriteComputedFixup(IntegerType.UInt32, smallStart, smallEnd, SumBytes);
    bw.MarkLabel(smallStart);
    bw.WriteBytes([1, 2, 3, 4]);
    bw.MarkLabel(smallEnd);

    // Overflow (> 4096 bytes) so CopyRangeTo binary searches chunks cleanly
    var bigStart = bw.CreateLabel();
    var bigEnd = bw.CreateLabel();
    bw.WriteComputedFixup(IntegerType.UInt32, bigStart, bigEnd, SumBytes);
    bw.MarkLabel(bigStart);
    var payload = new byte[12000];
    payload.AsSpan().Fill(3);
    bw.WriteBytes(payload);
    bw.MarkLabel(bigEnd);

    var raw = bw.ToArray();
    using var br = new SchemaBinaryReader(raw, Endianness.LittleEndian);
    Assert.That(br.ReadUInt32(), Is.EqualTo(10u));
    br.Position += 4;
    Assert.That(br.ReadUInt32(), Is.EqualTo(36000u));
  }

  [Test]
  public void TestStringsReadLineMultiChunkAndPaddingValidation() {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteLine("first");
    bw.WriteString("a\rb\r\n");
    bw.WriteNullTerminatedString("z");
    bw.WriteStringWithExactCharCount("hi", 5, ' ');
    bw.WriteStringWithExactByteCount(Encoding.UTF8, "ok", 4, '-');
    bw.WriteZeros(6000);
    var bigText = new string('x', 9000);
    bw.WriteString(bigText);
    bw.WriteByte((byte) '!');

    var data = bw.ToArray();
    using var ms = new MemoryStream(data, writable: false);
    using var br = new SchemaBinaryReader(
        ms,
        Endianness.LittleEndian,
        new SchemaValidationOptions { ValidatePadding = true });

    Assert.That(br.ReadLine(), Is.EqualTo("first"));
    Assert.That(br.ReadLine(), Is.EqualTo("a\rb"));
    Assert.That(br.ReadNullTerminatedString(), Is.EqualTo("z"));
    Assert.That(br.ReadString(5), Is.EqualTo("hi   "));
    Assert.That(br.ReadString(Encoding.UTF8, 4), Is.EqualTo("ok--"));
    br.SkipPadding(6000, 0);
    Assert.That(br.ReadUpTo('!'), Is.EqualTo(bigText));
    Assert.That(br.Eof, Is.True);

    using var badPadBr = new SchemaBinaryReader(
        [0, 0, 1, 0],
        Endianness.LittleEndian,
        new SchemaValidationOptions { ValidatePadding = true });
    var badEx = Assert.Catch<Exception>(() => badPadBr.SkipPadding(4, 0));
    Assert.That(badEx!.Message, Does.Contain("Expected 1 to be 0"));
  }

  [Test]
  public void TestSpecialNumbersVectorsHalvesGuidsInt128AndReadNewStatic() {
    using var bw = new SchemaBinaryWriter(Endianness.BigEndian);
    bw.WriteULeb128(300UL);
    bw.WriteSLeb128(-123456L);
    bw.WriteVlq(0x1FFFFUL);

    var vec = new Vector3(0.25f, 0.5f, 0.75f);
    bw.WriteVector3(vec, NumberType.UNorm16);

    var guids = new Guid[10];
    for (var i = 0; i < guids.Length; ++i) {
      guids[i] = Guid.NewGuid();
    }
    bw.WriteGuids(guids);

#if NET8_0_OR_GREATER
    var halves = new Half[] { (Half) 1.5f, (Half) (-2.25f), (Half) 3.5f };
    bw.WriteSystemHalves(halves);

    var u128s = new UInt128[20];
    var i128s = new Int128[20];
    for (var i = 0; i < 20; ++i) {
      u128s[i] = ((UInt128) (ulong) (i + 1) << 64) | (ulong) (i + 100);
      i128s[i] = -((Int128) (i + 50));
    }
    bw.WriteUInt128(u128s[0]);
    bw.WriteUInt128s(u128s);
    bw.WriteInt128s(i128s);
    new SimpleStaticItem { Value = 0xCAFEBABE }.Write(bw);
    new SimpleStaticItem { Value = 0x11223344 }.Write(bw);
#endif

    var bytes = bw.ToArray();
    using var br = new SchemaBinaryReader(bytes, Endianness.BigEndian);
    Assert.That(br.ReadULeb128(), Is.EqualTo(300UL));
    Assert.That(br.ReadSLeb128(), Is.EqualTo(-123456L));
    Assert.That(br.ReadVlq(), Is.EqualTo(0x1FFFFUL));

    var decVec = br.ReadVector3(NumberType.UNorm16);
    Assert.That(decVec.X, Is.EqualTo(vec.X).Within(1e-4f));
    Assert.That(decVec.Y, Is.EqualTo(vec.Y).Within(1e-4f));
    Assert.That(decVec.Z, Is.EqualTo(vec.Z).Within(1e-4f));

    var decGuids = br.ReadGuids(10);
    CollectionAssert.AreEqual(guids, decGuids);

#if NET8_0_OR_GREATER
    var decHalves = br.ReadSystemHalves(3);
    CollectionAssert.AreEqual(halves, decHalves);

    Assert.That(br.TryReadUInt128(out var firstU128), Is.True);
    Assert.That(firstU128, Is.EqualTo(u128s[0]));
    CollectionAssert.AreEqual(u128s, br.ReadUInt128s(20));
    CollectionAssert.AreEqual(i128s, br.ReadInt128s(20));

    var s1 = br.ReadNewStatic<SimpleStaticItem>();
    Assert.That(s1.Value, Is.EqualTo(0xCAFEBABEu));
    Span<SimpleStaticItem> arr = new SimpleStaticItem[1];
    br.ReadNewsStatic(arr);
    Assert.That(arr[0].Value, Is.EqualTo(0x11223344u));
#endif
    Assert.That(br.Eof, Is.True);
  }
}

