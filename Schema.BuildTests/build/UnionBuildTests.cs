using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;


namespace build;

internal partial class UnionBuildTests {
  public interface ISection : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class ImageSection : ISection {
    public ushort Width { get; set; }
    public ushort Height { get; set; }
  }

  [BinarySchema]
  public sealed partial class SoundSection : ISection {
    public uint SampleRate { get; set; }
  }

  [BinarySchema]
  public sealed partial class FallbackSection : ISection {
    public byte Stub { get; set; }
  }

  [BinarySchema]
  public sealed partial class ChildSection : ISection, IChildOf<TaggedEnvelope> {
    public TaggedEnvelope Parent { get; set; } = null!;
    public byte LocalFlag { get; set; }
  }

  [BinarySchema]
  public sealed partial class SectionPacket : IBinaryConvertible {
    [CharCount(4)]
    public string Magic { get; set; } = "INIT";

    [SwitchOn(nameof(Magic))]
    [SwitchCase("IMGE", typeof(ImageSection))]
    [SwitchCase("SOND", typeof(SoundSection))]
    public ISection Section { get; set; } = new ImageSection();
  }

  [BinarySchema]
  public sealed partial class TaggedEnvelope : IBinaryConvertible {
    public byte Tag { get; set; }

    [SwitchOn(nameof(Tag))]
    [SwitchCase(0, null)]
    [SwitchCase(1, typeof(ChildSection))]
    [SwitchCase(0x3b, typeof(FallbackSection))]
    [SwitchCase(0x3e, typeof(FallbackSection))]
    public ISection? Payload { get; set; }
  }

  public enum PayloadFormat : byte {
    NONE = 0,
    IMAGE = 1,
    SOUND = 2,
  }

  [BinarySchema]
  public sealed partial class NestedTagHeader : IBinaryConvertible {
    public PayloadFormat Format { get; set; }
  }

  [BinarySchema]
  public sealed partial class NestedTagEnvelope : IBinaryConvertible {
    public NestedTagHeader Header { get; } = new();

    [SwitchOn(nameof(Header.Format))]
    [SwitchCase(PayloadFormat.NONE, typeof(FallbackSection))]
    [SwitchCase(PayloadFormat.IMAGE, typeof(ImageSection))]
    [SwitchCase(PayloadFormat.SOUND, typeof(SoundSection))]
    public ISection Body { get; set; } = new SoundSection();
  }

  [Test]
  public async Task TestStringTaggedUnionAutoSyncsTagOnWriteAndRoundTrips() {
    var src = new SectionPacket {
        Magic = "STAL", // intentionally stale; Write must overwrite with "SOND"
        Section = new SoundSection { SampleRate = 48000 },
    };

    var dst = await BinarySchemaAssert.WritesAndReadsIdentically(src);
    Assert.AreEqual("SOND", dst.Magic);
    Assert.IsInstanceOf<SoundSection>(dst.Section);
    Assert.AreEqual(48000u, ((SoundSection) dst.Section).SampleRate);
  }

  [Test]
  public async Task TestUnionWithNullCaseChildAndMultiTagFallback() {
    var childEnvelope = new TaggedEnvelope {
        Payload = new ChildSection { LocalFlag = 0x5A },
    };
    var read1 = await BinarySchemaAssert.WritesAndReadsIdentically(childEnvelope);
    Assert.AreEqual(1, read1.Tag);
    var child = (ChildSection) read1.Payload!;
    Assert.AreSame(read1, child.Parent);
    Assert.AreEqual(0x5A, child.LocalFlag);

    var nullEnvelope = new TaggedEnvelope { Tag = 99, Payload = null };
    var read2 = await BinarySchemaAssert.WritesAndReadsIdentically(nullEnvelope);
    Assert.AreEqual(0, read2.Tag);
    Assert.IsNull(read2.Payload);

    var multiTagEnvelope = new TaggedEnvelope {
        Tag = 0x3e,
        Payload = new FallbackSection { Stub = 0x12 },
    };
    var read3 = await BinarySchemaAssert.WritesAndReadsIdentically(multiTagEnvelope);
    Assert.AreEqual(0x3e, read3.Tag);
    Assert.AreEqual(0x12, ((FallbackSection) read3.Payload!).Stub);
  }

  [Test]
  public async Task TestNestedHeaderEnumSwitchOnRoundTrips() {
    var src = new NestedTagEnvelope {
        Body = new ImageSection { Width = 640, Height = 480 },
    };

    var dst = await BinarySchemaAssert.WritesAndReadsIdentically(src);

    Assert.AreEqual(PayloadFormat.IMAGE, dst.Header.Format);
    var image = (ImageSection) dst.Body;
    Assert.AreEqual(640, image.Width);
    Assert.AreEqual(480, image.Height);
  }

  [BinarySchema]
  public partial class BaseUnionPayload : IBinaryConvertible {
    public byte A { get; set; }
  }

  [BinarySchema]
  public partial class DerivedUnionPayload : BaseUnionPayload {
    public byte B { get; set; }
  }

  [BinarySchema]
  public partial class SameContainerUnion : IBinaryConvertible {
    [NullTerminated]
    public string Tag { get; set; } = "";

    [SwitchOn(nameof(Tag))]
    [SwitchCase("}", typeof(BaseUnionPayload))]
    [SwitchCase("+", typeof(DerivedUnionPayload))]
    public BaseUnionPayload Payload { get; set; } = null!;
  }

  [BinarySchema]
  public partial class ParentTagHost : IBinaryConvertible {
    [NullTerminated]
    public string Tag { get; set; } = "}";
    public ChildUnionChild Child { get; set; } = new();

    [BinarySchema]
    public partial class ChildUnionChild : IBinaryConvertible, IChildOf<ParentTagHost> {
      public ParentTagHost Parent { get; set; } = null!;

      [SwitchOn(nameof(Parent.Tag))]
      [SwitchCase("}", typeof(BaseUnionPayload))]
      [SwitchCase("+", typeof(DerivedUnionPayload))]
      public BaseUnionPayload Payload { get; set; } = null!;
    }
  }

  [Test]
  public void TestSwitchOnParentTagAndDerivedBeforeBaseOrder() {
    var host = new ParentTagHost {
        Tag = "+",
        Child = new ParentTagHost.ChildUnionChild {
            Payload = new DerivedUnionPayload { A = 1, B = 2 },
        },
    };

    var ms = new MemoryStream();
    var bw = new SchemaBinaryWriter();
    host.Write(bw);
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;

    var br = new SchemaBinaryReader(ms);
    var parsedHost = br.ReadNew<ParentTagHost>();
    Assert.That(parsedHost.Tag, Is.EqualTo("+"));
    Assert.That(parsedHost.Child.Payload, Is.TypeOf<DerivedUnionPayload>());
    var derived = (DerivedUnionPayload) parsedHost.Child.Payload;
    Assert.That(derived.A, Is.EqualTo(1));
    Assert.That(derived.B, Is.EqualTo(2));

    var same = new SameContainerUnion {
        Payload = new DerivedUnionPayload { A = 3, B = 4 },
    };
    var ms2 = new MemoryStream();
    var bw2 = new SchemaBinaryWriter();
    same.Write(bw2);
    bw2.CompleteAndCopyTo(ms2);
    ms2.Position = 0;

    var br2 = new SchemaBinaryReader(ms2);
    var parsedSame = br2.ReadNew<SameContainerUnion>();
    Assert.That(parsedSame.Tag, Is.EqualTo("+"));
    Assert.That(parsedSame.Payload, Is.TypeOf<DerivedUnionPayload>());
  }

  [BinarySchema]
  public sealed partial class DefaultFallbackPacket : IBinaryConvertible {
    public byte Kind { get; set; }

    [SwitchOn(nameof(Kind))]
    [SwitchCase(1, typeof(ImageSection))]
    [SwitchDefault(typeof(FallbackSection))]
    public ISection? Body { get; set; }
  }

  [BinarySchema]
  public sealed partial class DefaultNullPacket : IBinaryConvertible {
    public byte Kind { get; set; }

    [SwitchOn(nameof(Kind))]
    [SwitchCase(1, typeof(ImageSection))]
    [SwitchDefault(null)]
    public ISection? Body { get; set; }
  }

  [Test]
  public async Task TestSwitchDefaultFallbackAndNullRoundTrip() {
    var fallback = new DefaultFallbackPacket {
        Kind = 0x77,
        Body = new FallbackSection { Stub = 0x42 },
    };

    var bw = new SchemaBinaryWriter();
    fallback.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var parsedFallback = br.ReadNew<DefaultFallbackPacket>();
    Assert.AreEqual(0x77, parsedFallback.Kind);
    Assert.That(parsedFallback.Body, Is.TypeOf<FallbackSection>());
    Assert.AreEqual(0x42, ((FallbackSection) parsedFallback.Body!).Stub);

    var nullSrc = new DefaultNullPacket {
        Kind = 0x99,
        Body = null,
    };
    var bw2 = new SchemaBinaryWriter();
    nullSrc.Write(bw2);
    var bytes2 = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw2);

    using var br2 = new SchemaBinaryReader(new MemoryStream(bytes2));
    var parsedNull = br2.ReadNew<DefaultNullPacket>();
    Assert.AreEqual(0x99, parsedNull.Kind);
    Assert.IsNull(parsedNull.Body);

    await BinarySchemaAssert.WritesAndReadsIdentically(fallback);
    await BinarySchemaAssert.WritesAndReadsIdentically(nullSrc);
  }

  public interface IOpcodedCmd : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class NopOpcodeCmd : IOpcodedCmd {
    public byte Padding { get; set; }
  }

  [BinarySchema]
  public sealed partial class MutableRangeCmd : IOpcodedCmd {
    [SwitchTag]
    public byte Opcode { get; set; }

    public byte LowArg { get; set; }
  }

  [BinarySchema]
  public sealed partial record RecordSwitchTagCmd(
      [property: SwitchTag] byte Opcode,
      ushort Arg) : IOpcodedCmd;

  [BinarySchema]
  public sealed partial class ComputedTagUnionEnvelope : IBinaryConvertible {
    public byte RawOpcode { get; set; }

    [Ignore]
    public byte OpcodeClass => (byte) (this.RawOpcode >> 4);

    [SwitchOn(nameof(OpcodeClass))]
    [SwitchCase(typeof(NopOpcodeCmd), (byte) 0, (byte) 1)]
    [SwitchCaseRange((byte) 2, (byte) 7, typeof(MutableRangeCmd))]
    [SwitchCaseRange((byte) 8, (byte) 15, typeof(RecordSwitchTagCmd))]
    public IOpcodedCmd Command { get; set; } = new NopOpcodeCmd();
  }

  private static async Task<T> RoundTripAndReadAsync<T>(
      T value,
      bool assertExactLength = true)
      where T : IBinaryConvertible, new() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        value,
        assertExactLength: assertExactLength);
    var bw = new SchemaBinaryWriter();
    value.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var copy = new T();
    copy.Read(br);
    return copy;
  }

  [Test]
  public async Task TestComputedTagMultiTagRangeAndSwitchTagRoundTrip() {
    var nop = new ComputedTagUnionEnvelope {
        RawOpcode = 0x10,
        Command = new NopOpcodeCmd { Padding = 0x5A },
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(nop);

    var rangeMutable = new ComputedTagUnionEnvelope {
        RawOpcode = 0x53,
        Command = new MutableRangeCmd { LowArg = 0xAB },
    };
    var readBack1 = await RoundTripAndReadAsync(rangeMutable);
    Assert.That(readBack1.Command, Is.TypeOf<MutableRangeCmd>());
    Assert.That(((MutableRangeCmd) readBack1.Command).Opcode, Is.EqualTo(0x05));
    Assert.That(((MutableRangeCmd) readBack1.Command).LowArg, Is.EqualTo(0xAB));

    var recordSwitchTag = new ComputedTagUnionEnvelope {
        RawOpcode = 0xE2,
        Command = new RecordSwitchTagCmd(0, 0x1234),
    };
    var readBack2 = await RoundTripAndReadAsync(recordSwitchTag);
    Assert.That(readBack2.Command, Is.TypeOf<RecordSwitchTagCmd>());
    var rec = (RecordSwitchTagCmd) readBack2.Command;
    Assert.That(rec.Opcode, Is.EqualTo(0x0E));
    Assert.That(rec.Arg, Is.EqualTo(0x1234));
  }

  [BinarySchema]
  public sealed partial class SwitchTagInlineStream : IBinaryConvertible {
    [SwitchOnElements(IntegerType.Byte, EndTag = (byte) 0xFF)]
    [SwitchCase((byte) 0x01, typeof(NopOpcodeCmd))]
    [SwitchCaseRange((byte) 0xE0, (byte) 0xEF, typeof(RecordSwitchTagCmd))]
    public List<IOpcodedCmd> Commands { get; } = [];
  }

  [Test]
  public async Task TestSwitchOnElementsSwitchTagAndRangePreservesSpecificTagOnWrite() {
    var src = new SwitchTagInlineStream();
    src.Commands.Add(new NopOpcodeCmd { Padding = 0x11 });
    src.Commands.Add(new RecordSwitchTagCmd(0xE0, 0x1020));
    src.Commands.Add(new RecordSwitchTagCmd(0xED, 0x3040));

    var dst = await RoundTripAndReadAsync(src);
    Assert.That(dst.Commands, Has.Count.EqualTo(3));
    Assert.That(((RecordSwitchTagCmd) dst.Commands[1]).Opcode, Is.EqualTo(0xE0));
    Assert.That(((RecordSwitchTagCmd) dst.Commands[2]).Opcode, Is.EqualTo(0xED));
    Assert.That(((RecordSwitchTagCmd) dst.Commands[2]).Arg, Is.EqualTo(0x3040));
  }

  // Simulated segmented opcode stream composition (F3DZEX2-style):
  // [FixedSize(8)], MSB-first [BitFieldSchema], [RAtPointer(Resolver = ...)],
  // computed [Ignore] [SwitchOn], PeekTag = true [SwitchOnElements],
  // multi-tag [SwitchCase], [SwitchCaseRange], and [SwitchTag].
  public enum GbiOpcode : byte {
    NOOP = 0x00,
    VTX = 0x01,
    DL = 0xDE,
    ENDDL = 0xDF,
    RDPPIPESYNC = 0xE7,
    SETCOMBINE = 0xFC,
    SETTILE = 0xF5,
  }

  public interface IGbiCommand : IBinaryConvertible;
  public interface IGbiDeserializableCommand : IBinaryDeserializable;

  [BinarySchema]
  [FixedSize(8)]
  public sealed partial class GbiNoopCommand : IGbiCommand, IGbiDeserializableCommand {
    public GbiOpcode Opcode { get; set; } = GbiOpcode.NOOP;
    public byte SubKind { get; set; }
  }

  [BitFieldSchema(IntegerType.UInt16, BitOrder.MsbFirst)]
  public partial struct PackedVtxParams : IBinaryConvertible {
    public PackedVtxParams(byte count, byte bufferOffset) {
      this.Count = count;
      this.BufferOffset = bufferOffset;
    }

    [Bits(8)]
    public partial byte Count { get; private set; }

    [PadBits(1)]
    [Bits(7)]
    public partial byte BufferOffset { get; private set; }
  }

  [BinarySchema]
  [FixedSize(8)]
  public sealed partial class GbiVtxCommand : IGbiDeserializableCommand, IChildOf<SegmentedReadOnlyDisplayListDoc> {
    [Ignore]
    public SegmentedReadOnlyDisplayListDoc Parent { get; set; } = null!;

    public GbiOpcode Opcode { get; set; } = GbiOpcode.VTX;
    public PackedVtxParams Params { get; set; }
    public byte Unused { get; set; }
    public uint SegmentedAddress { get; set; }

    [RAtPointer(nameof(SegmentedAddress),
                Resolver = nameof(Parent.SegmentResolver))]
    [RElementCount(nameof(Params.Count))]
    public List<short> Positions { get; } = [];
  }

  [BinarySchema]
  [FixedSize(8)]
  public sealed partial class GbiShortOpcodeCommand : IGbiCommand, IGbiDeserializableCommand {
    public GbiOpcode Opcode { get; set; }
    public ushort Param { get; set; }
  }

  [BinarySchema]
  [FixedSize(8)]
  public sealed partial class GbiGenericRdpCommand : IGbiCommand, IGbiDeserializableCommand {
    public byte OpcodeByte { get; set; }
    public PackedVtxParams Params { get; set; }
    public byte Unused { get; set; }
    public uint Payload { get; set; }
  }

  public sealed class BankSegmentResolver(byte[] bank04) : ISchemaPointerResolver<uint> {
    public bool TryOpenReaderAt(uint address, out IBinaryReader? reader) {
      var bank = address >> 24;
      var rel = (int) (address & 0x00FFFFFF);
      if (bank != 0x04 || rel < 0 || rel > bank04.Length) {
        reader = null;
        return false;
      }
      var stream = new MemoryStream(bank04, rel, bank04.Length - rel, writable: false);
      reader = new SchemaBinaryReader(stream, Endianness.BigEndian);
      return true;
    }
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  public sealed partial class SegmentedDisplayListDoc : IBinaryConvertible {
    [WPointerTo(nameof(Commands))]
    public uint CommandListOffset { get; set; }

    [RAtPointer(nameof(CommandListOffset))]
    [SwitchOnElements(typeof(GbiOpcode), PeekTag = true, EndTag = GbiOpcode.ENDDL)]
    [SwitchCase(GbiOpcode.NOOP, typeof(GbiNoopCommand))]
    [SwitchCase(typeof(GbiShortOpcodeCommand), GbiOpcode.VTX, GbiOpcode.DL, GbiOpcode.RDPPIPESYNC)]
    [SwitchCaseRange(GbiOpcode.SETTILE, GbiOpcode.SETCOMBINE, typeof(GbiGenericRdpCommand))]
    public List<IGbiCommand> Commands { get; } = [];
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  public sealed partial class SegmentedReadOnlyDisplayListDoc : IBinaryDeserializable {
    [Ignore]
    public BankSegmentResolver SegmentResolver { get; set; } = new([]);

    public uint CommandListOffset { get; set; }

    [RAtPointer(nameof(CommandListOffset))]
    [SwitchOnElements(typeof(GbiOpcode), PeekTag = true, EndTag = GbiOpcode.ENDDL)]
    [SwitchCase(GbiOpcode.NOOP, typeof(GbiNoopCommand))]
    [SwitchCase(GbiOpcode.VTX, typeof(GbiVtxCommand))]
    [SwitchCase(typeof(GbiShortOpcodeCommand), GbiOpcode.DL, GbiOpcode.RDPPIPESYNC)]
    [SwitchCaseRange(GbiOpcode.SETTILE, GbiOpcode.SETCOMBINE, typeof(GbiGenericRdpCommand))]
    public List<IGbiDeserializableCommand> Commands { get; } = [];
  }

  [Test]
  public async Task TestOpcodeStreamCompositionRoundTrip() {
    var src = new SegmentedDisplayListDoc();
    src.Commands.Add(new GbiNoopCommand { Opcode = GbiOpcode.NOOP, SubKind = 0x22 });
    src.Commands.Add(new GbiShortOpcodeCommand { Opcode = GbiOpcode.RDPPIPESYNC, Param = 0x55AA });
    src.Commands.Add(new GbiGenericRdpCommand {
        OpcodeByte = (byte) GbiOpcode.SETTILE,
        Params = new PackedVtxParams(3, 5),
        Unused = 0x12,
        Payload = 0x789ABCDEu,
    });
    src.Commands.Add(new GbiGenericRdpCommand {
        OpcodeByte = (byte) GbiOpcode.SETCOMBINE,
        Params = new PackedVtxParams(1, 7),
        Unused = 0x34,
        Payload = 0x22223333u,
    });

    var dst = await RoundTripAndReadAsync(src, assertExactLength: false);
    Assert.That(dst.Commands, Has.Count.EqualTo(4));
    Assert.That(dst.Commands[0], Is.TypeOf<GbiNoopCommand>());
    Assert.That(dst.Commands[1], Is.TypeOf<GbiShortOpcodeCommand>());
    Assert.That(((GbiShortOpcodeCommand) dst.Commands[1]).Opcode, Is.EqualTo(GbiOpcode.RDPPIPESYNC));
    Assert.That(((GbiShortOpcodeCommand) dst.Commands[1]).Param, Is.EqualTo(0x55AA));
    Assert.That(((GbiGenericRdpCommand) dst.Commands[2]).OpcodeByte, Is.EqualTo((byte) GbiOpcode.SETTILE));
    Assert.That(((GbiGenericRdpCommand) dst.Commands[2]).Params.Count, Is.EqualTo(3));
    Assert.That(((GbiGenericRdpCommand) dst.Commands[2]).Params.BufferOffset, Is.EqualTo(5));
    Assert.That(((GbiGenericRdpCommand) dst.Commands[3]).OpcodeByte, Is.EqualTo((byte) GbiOpcode.SETCOMBINE));

    // Verify segmented VTX command read resolving 0x04000004 via [RAtPointer(Resolver = ...)]
    // alongside PeekTag = true + MSB-first PackedVtxParams + [FixedSize(8)].
    var bankMs = new MemoryStream();
    var bankBw = new SchemaBinaryWriter(Endianness.BigEndian);
    bankBw.WriteInt32(0); // 4 reserved bytes at bank04+0x00
    bankBw.WriteInt16s([100, 200, 300, -100, -200, -300]); // bank04+0x04
    await bankBw.CompleteAndCopyToAsync(bankMs);
    var bank04 = bankMs.ToArray();

    var ms = new MemoryStream();
    var segBw = new SchemaBinaryWriter(Endianness.BigEndian);
    // 0x00: CommandListOffset = 0x04
    segBw.WriteUInt32(0x04);
    // 0x04: GbiVtxCommand (FixedSize(8)):
    //   byte 0: 0x01 (VTX)
    //   byte 1-2: PackedVtxParams (MSB-first): Count = 6 (0x06), Reserved=0, BufferOffset=2 -> 0x06, 0x02
    //   byte 3: Unused = 0
    //   byte 4..7: Segmented uint address 0x04000004 -> bank 4 offset 0x04!
    segBw.WriteByte((byte) GbiOpcode.VTX);
    segBw.WriteByte(6);
    segBw.WriteByte(2);
    segBw.WriteByte(0);
    segBw.WriteUInt32(0x04000004u);
    // 0x0C: ENDDL
    segBw.WriteByte((byte) GbiOpcode.ENDDL);
    await segBw.CompleteAndCopyToAsync(ms);
    ms.Position = 0;

    using var segBr = new SchemaBinaryReader(ms, Endianness.BigEndian);
    var vtxDoc = new SegmentedReadOnlyDisplayListDoc {
        SegmentResolver = new BankSegmentResolver(bank04),
    };
    vtxDoc.Read(segBr);
    Assert.That(vtxDoc.Commands, Has.Count.EqualTo(1));
    Assert.That(vtxDoc.Commands[0], Is.TypeOf<GbiVtxCommand>());
    var vtxCmd = (GbiVtxCommand) vtxDoc.Commands[0];
    Assert.That(vtxCmd.Params.Count, Is.EqualTo(6));
    Assert.That(vtxCmd.Params.BufferOffset, Is.EqualTo(2));
    Assert.That(vtxCmd.Positions, Is.EqualTo(new short[] { 100, 200, 300, -100, -200, -300 }));
  }

  public interface IReversedPreSection : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class VsclSection : IReversedPreSection {
    public float Scale { get; set; }
  }

  [BinarySchema]
  public sealed partial class RnodSection : IReversedPreSection {
    [ElementCount<uint>]
    public int[] Indices { get; set; } = [];
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  [Magic("NODE", ReverseBytes = true)]
  public sealed partial class ReversedNodeWithPeekEndTag : IBinaryConvertible {
    [SwitchOnElements<string>(
        TagCharCount = 4,
        SizeType = IntegerType.UInt32,
        EndTag = "MATL",
        PeekEndTag = true,
        ReverseBytes = true)]
    [SwitchCase("VSCL", typeof(VsclSection))]
    [SwitchCase("RNOD", typeof(RnodSection))]
    public List<IReversedPreSection> PreMatl { get; } = [];

    [Magic("MATL", ReverseBytes = true)]
    [ElementCount<uint>]
    public uint[] Materials { get; set; } = [];
  }

  [Test]
  public async Task TestReversedTagSwitchWithPeekEndTagRoundTrip() {
    var src = new ReversedNodeWithPeekEndTag {
        Materials = [0x12345678u],
    };
    src.PreMatl.Add(new VsclSection { Scale = 2.5f });
    src.PreMatl.Add(new RnodSection { Indices = [10, 20] });

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    // NODE -> "EDON"
    CollectionAssert.AreEqual(
        new byte[] { (byte) 'E', (byte) 'D', (byte) 'O', (byte) 'N' },
        bytes[..4]);
    // VSCL -> "LCSV"
    CollectionAssert.AreEqual(
        new byte[] { (byte) 'L', (byte) 'C', (byte) 'S', (byte) 'V' },
        bytes[4..8]);

    var dst = await RoundTripAndReadAsync(src);
    Assert.AreEqual(2, dst.PreMatl.Count);
    Assert.AreEqual(2.5f, ((VsclSection) dst.PreMatl[0]).Scale);
    CollectionAssert.AreEqual(new[] { 10, 20 }, ((RnodSection) dst.PreMatl[1]).Indices);
    CollectionAssert.AreEqual(new[] { 0x12345678u }, dst.Materials);
  }

  [BinarySchema]
  public sealed partial class ReversedLongTagItem : IReversedPreSection {
    public ushort Val { get; set; }
  }

  [BinarySchema]
  public sealed partial class ReversedWrittenEndTagStream : IBinaryConvertible {
    [SwitchOnElements<string>(
        TagCharCount = 10,
        SizeType = IntegerType.UInt32,
        EndTag = "ENDMARKER!",
        ReverseBytes = true)]
    [SwitchCase("AB", typeof(VsclSection))]
    [SwitchCase("LONGTAG123", typeof(ReversedLongTagItem))]
    public List<IReversedPreSection> Entries { get; } = [];
  }

  [BinarySchema]
  public sealed partial class EndTagIncludesSizeWithHeaderStream : IBinaryConvertible {
    [SwitchOnElements(IntegerType.Byte, SizeType = IntegerType.UInt32, IncludedHeaderBytes = 5, EndTag = (byte) 0xFF, EndTagIncludesSize = true)]
    [SwitchCase((byte) 1, typeof(NopOpcodeCmd))]
    public List<IOpcodedCmd> Items { get; } = [];
  }

  [BinarySchema]
  public sealed partial class SwitchDefaultNullableUnion : IBinaryConvertible {
    public byte Kind { get; set; }

    [SwitchOn(nameof(Kind))]
    [SwitchCase((byte) 1, typeof(NopOpcodeCmd))]
    [SwitchDefault(null)]
    public IOpcodedCmd? Payload { get; set; }
  }

  [Test]
  public async Task TestWrittenReversedEndTagLongTagIncludedSizeAndSwitchDefault() {
    var revSrc = new ReversedWrittenEndTagStream();
    revSrc.Entries.Add(new VsclSection { Scale = 3.25f });
    revSrc.Entries.Add(new ReversedLongTagItem { Val = 0x4567 });
    var revDst = await RoundTripAndReadAsync(revSrc);
    Assert.AreEqual(2, revDst.Entries.Count);
    Assert.AreEqual(3.25f, ((VsclSection) revDst.Entries[0]).Scale);
    Assert.AreEqual(0x4567, ((ReversedLongTagItem) revDst.Entries[1]).Val);

    var incSrc = new EndTagIncludesSizeWithHeaderStream();
    incSrc.Items.Add(new NopOpcodeCmd { Padding = 0x99 });
    var incDst = await RoundTripAndReadAsync(incSrc);
    Assert.AreEqual(1, incDst.Items.Count);
    Assert.AreEqual(0x99, ((NopOpcodeCmd) incDst.Items[0]).Padding);

    var defNull = new SwitchDefaultNullableUnion { Kind = 0, Payload = null };
    var defDst = await RoundTripAndReadAsync(defNull);
    Assert.IsNull(defDst.Payload);
  }
}

