using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class IfBuildTests {
  [BinarySchema]
  public partial class AlignedContainer : IBinaryConvertible {
    public int Value { get; set; }
  }

  [BinarySchema]
  public partial class AlignWithIfWrapper : IBinaryConvertible {
    [If(IntegerType.Byte)]
    [AlignStart(4)]
    public AlignedContainer? AlignedImmediate { get; set; }

    [IntegerFormat(IntegerType.Byte)]
    public bool Flag { get; private set; }

    public AlignWithIfWrapper SetFlag(bool value) {
      this.Flag = value;
      return this;
    }

    [RIf(nameof(Flag))]
    [AlignStart(4)]
    public AlignedContainer? AlignedOther { get; set; }
  }

  [Test]
  public async Task TestNullSkipsAlignStart() {
    var wrapper = new AlignWithIfWrapper {
        AlignedImmediate = null,
        AlignedOther = null,
    }.SetFlag(false);

    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(new byte[] { 0, 0 }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<AlignWithIfWrapper>();
    Assert.IsNull(read.AlignedImmediate);
    Assert.IsFalse(read.Flag);
    Assert.IsNull(read.AlignedOther);

    await BinarySchemaAssert.WritesAndReadsIdentically(wrapper);
  }

  [Test]
  public async Task TestTrueValuesAlignAndRoundTrip() {
    var wrapper = new AlignWithIfWrapper {
        AlignedImmediate = new AlignedContainer { Value = 0x11223344 },
        AlignedOther = new AlignedContainer { Value = 0x55667788 },
    }.SetFlag(true);

    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(
        new byte[] {
            1, 0, 0, 0,
            0x44, 0x33, 0x22, 0x11,
            1, 0, 0, 0,
            0x88, 0x77, 0x66, 0x55,
        },
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<AlignWithIfWrapper>();
    Assert.AreEqual(0x11223344, read.AlignedImmediate?.Value);
    Assert.IsTrue(read.Flag);
    Assert.AreEqual(0x55667788, read.AlignedOther?.Value);
  }

  [System.Flags]
  public enum PacketMask : uint {
    None = 0,
    HasExtra = 1 << 2,
  }

  public enum SchemaVer : byte {
    V1 = 1,
    V2 = 2,
    V3 = 3,
  }

  [BinarySchema]
  public partial class VersionedAndFlaggedPacket : IBinaryConvertible {
    [WHasValue(nameof(OptionalName))]
    public byte HasNameFlag { get; private set; }

    [IntegerFormat(IntegerType.Byte)]
    public bool OmitTag { get; private set; }

    public PacketMask Mask { get; private set; }
    public SchemaVer Version { get; private set; }

    public VersionedAndFlaggedPacket SetHeaders(
        bool omitTag,
        PacketMask mask,
        SchemaVer version) {
      this.OmitTag = omitTag;
      this.Mask = mask;
      this.Version = version;
      return this;
    }

    [RIf(nameof(HasNameFlag), IfCompare.NotEqual, 0)]
    [NullTerminated]
    public string? OptionalName { get; set; }

    [RIfNot(nameof(OmitTag))]
    public ushort? Tag { get; set; }

    [RIfFlag(nameof(Mask), PacketMask.HasExtra)]
    public uint? ExtraValue { get; set; }

    [RIf(nameof(Version), IfCompare.GreaterOrEqual, SchemaVer.V2)]
    public uint? V2Payload { get; set; }
  }

  [Test]
  public async Task TestConditionalShortcutsAndWHasValueRoundTrip() {
    var present = new VersionedAndFlaggedPacket {
        OptionalName = "hi",
        Tag = 0x1234,
        ExtraValue = 0xCAFEBABE,
        V2Payload = 0x99887766,
    }.SetHeaders(false, PacketMask.HasExtra, SchemaVer.V3);

    var bw = new SchemaBinaryWriter();
    present.Write(bw);
    var presentBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(presentBytes));
    var readPresent = br.ReadNew<VersionedAndFlaggedPacket>();
    Assert.AreEqual(1, readPresent.HasNameFlag);
    Assert.AreEqual("hi", readPresent.OptionalName);
    Assert.AreEqual((ushort) 0x1234, readPresent.Tag);
    Assert.AreEqual(0xCAFEBABEu, readPresent.ExtraValue);
    Assert.AreEqual(0x99887766u, readPresent.V2Payload);

    var absent = new VersionedAndFlaggedPacket {
        OptionalName = null,
        Tag = 999,
        ExtraValue = 999,
        V2Payload = 999,
    }.SetHeaders(true, PacketMask.None, SchemaVer.V1);

    var bwAbsent = new SchemaBinaryWriter();
    absent.Write(bwAbsent);
    var absentBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwAbsent);

    using var brAbsent = new SchemaBinaryReader(new MemoryStream(absentBytes));
    var readAbsent = brAbsent.ReadNew<VersionedAndFlaggedPacket>();
    Assert.AreEqual(0, readAbsent.HasNameFlag);
    Assert.IsNull(readAbsent.OptionalName);
    Assert.IsNull(readAbsent.Tag);
    Assert.IsNull(readAbsent.ExtraValue);
    Assert.IsNull(readAbsent.V2Payload);

    await BinarySchemaAssert.WritesAndReadsIdentically(present);
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new VersionedAndFlaggedPacket {
            OptionalName = null,
            Tag = null,
            ExtraValue = null,
            V2Payload = null,
        }.SetHeaders(true, PacketMask.None, SchemaVer.V1));
  }

  [System.Flags]
  public enum Slice4Flags : byte {
    None = 0,
    HasA = 1 << 0,
    OmitB = 1 << 1,
    OpaqueUnknown = 1 << 7,
  }

  public enum Slice4Enum : short {
    Zero = 0,
    Active = 5,
    Invalid = -1,
  }

  [BinarySchema]
  public partial class FlagPropagationAndIsNullPacket : IBinaryConvertible {
    [WIsNull(nameof(NotOmitted))]
    [IntegerFormat(IntegerType.Byte)]
    public bool OmitField { get; private set; }

    [WHasValueFlag(Slice4Flags.HasA, nameof(ValA))]
    [WIsNullFlag(Slice4Flags.OmitB, nameof(ValB))]
    public Slice4Flags Flags { get; private set; }

    public FlagPropagationAndIsNullPacket SetFlags(Slice4Flags flags) {
      this.Flags = flags;
      return this;
    }

    [RIfNot(nameof(OmitField))]
    public uint? NotOmitted { get; set; }

    [RIfFlag(nameof(Flags), Slice4Flags.HasA)]
    public short? ValA { get; set; }

    [RIfNotFlag(nameof(Flags), Slice4Flags.OmitB)]
    public ushort? ValB { get; set; }
  }

  [BinarySchema]
  public partial class ScopedRemainingBytesPacket : IBinaryConvertible {
    [WSizeOfMember(nameof(Body))]
    public uint BodySize { get; private set; }

    [RScopedSize(nameof(BodySize))]
    public ScopedRemainingBody Body { get; set; } = new();

    public uint TrailingOuterSentinel { get; set; }
  }

  [BinarySchema]
  public partial class ScopedRemainingBody : IBinaryConvertible {
    public uint RequiredHeader { get; set; }

    [RIfRemainingBytesAtLeast(4)]
    public uint? OptionalExtension { get; set; }
  }

  [BinarySchema]
  [FixedSize(0x10)]
  public partial class FixedSizeWithTrailingOption : IBinaryConvertible {
    public uint First { get; set; }
    public uint Second { get; set; }
    public uint Third { get; set; }

    [RIfRemainingBytesAtLeast(8)]
    public ulong? OptionalEightByteTail { get; set; }
  }

  [BinarySchema]
  public partial class OuterAfterFixedPacket : IBinaryConvertible {
    public FixedSizeWithTrailingOption Fixed { get; set; } = new();
    public ulong AfterFixed { get; set; }
  }

  [BinarySchema]
  public partial class NullIfSamplesPacket : IBinaryConvertible {
    [NullIf(-1f)]
    public float? ExactFloat { get; set; }

    [NullIf(IfCompare.Less, 0f, Sentinel = -1f)]
    public float? NonNegativeFloat { get; set; }

    [NullIf(float.NaN)]
    public float? NaNFloat { get; set; }

    [NullIf(double.NaN)]
    public double? NaNDouble { get; set; }

    [NullIf(Slice4Enum.Invalid)]
    public Slice4Enum? EnumDefaultWire { get; set; }

    [IntegerFormat(IntegerType.UInt16)]
    [NullIf((ushort) 0xFFFF)]
    public Slice4Enum? EnumNarrowWire { get; set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? TriStateBool { get; set; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf(false)]
    public bool? FalseSentinelBool { get; set; }

    [NullIf(IfCompare.Less, 0, Sentinel = -1)]
    [IntegerFormat(IntegerType.SByte)]
    public int? NarrowInt { get; set; }

    [NullIf(-99)]
    public int? ReadOnlySentinel { get; } = null;
  }

  [BinarySchema]
  public partial class ReadNewNullIfPacket : IBinaryConvertible<ReadNewNullIfPacket> {
    public ReadNewNullIfPacket(float? value, bool? flag) {
      this.Value = value;
      this.Flag = flag;
    }

    [NullIf(IfCompare.Less, 0f, Sentinel = -1f)]
    public float? Value { get; }

    [IntegerFormat(IntegerType.Byte)]
    [NullIf((byte) 0xFF)]
    public bool? Flag { get; }
  }

  [Test]
  public async Task TestWIsNullAndFlagPropagationPreservesUnknownBits() {
    var packet = new FlagPropagationAndIsNullPacket {
        NotOmitted = null,
        ValA = 123,
        ValB = 456,
    }.SetFlags(Slice4Flags.OpaqueUnknown | Slice4Flags.OmitB); // stale OmitB bit gets cleared, OpaqueUnknown kept!

    var bw = new SchemaBinaryWriter();
    packet.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<FlagPropagationAndIsNullPacket>();
    Assert.IsTrue(read.OmitField);
    Assert.AreEqual(Slice4Flags.OpaqueUnknown | Slice4Flags.HasA, read.Flags);
    Assert.IsNull(read.NotOmitted);
    Assert.AreEqual((short) 123, read.ValA);
    Assert.AreEqual((ushort) 456, read.ValB);

    await BinarySchemaAssert.WritesAndReadsIdentically(new FlagPropagationAndIsNullPacket {
        NotOmitted = 0xAABBCCDDu,
        ValA = null,
        ValB = null,
    }.SetFlags(Slice4Flags.OpaqueUnknown));
  }

  [Test]
  public async Task TestRIfRemainingBytesAtLeastScopedAndFixedBounds() {
    var shortScoped = new ScopedRemainingBytesPacket {
        Body = new ScopedRemainingBody { RequiredHeader = 0x11223344u, OptionalExtension = null },
        TrailingOuterSentinel = 0xDEADBEEFu,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(shortScoped);

    // Manually add 2 padding bytes inside BodySize (= 6 bytes total for Body), still < 4 remaining after header!
    var paddedShortBytes = new byte[] {
        6, 0, 0, 0,
        0x44, 0x33, 0x22, 0x11,
        0xCC, 0xCC, // 2 trailing bytes inside scope (< 4)
        0xEF, 0xBE, 0xAD, 0xDE,
    };
    using (var br = new SchemaBinaryReader(new MemoryStream(paddedShortBytes))) {
      var decoded = br.ReadNew<ScopedRemainingBytesPacket>();
      Assert.AreEqual(0x11223344u, decoded.Body.RequiredHeader);
      Assert.IsNull(decoded.Body.OptionalExtension);
      Assert.AreEqual(0xDEADBEEFu, decoded.TrailingOuterSentinel);
    }

    var withExtension = new ScopedRemainingBytesPacket {
        Body = new ScopedRemainingBody { RequiredHeader = 1, OptionalExtension = 2 },
        TrailingOuterSentinel = 3,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(withExtension);

    // FixedSize(0x10): after three uints (12 bytes), only 4 bytes remain inside FixedSize even though AfterFixed follows!
    var outerFixed = new OuterAfterFixedPacket {
        Fixed = new FixedSizeWithTrailingOption {
            First = 1,
            Second = 2,
            Third = 3,
            OptionalEightByteTail = null,
        },
        AfterFixed = 0x1122334455667788UL,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(outerFixed);
  }

  [Test]
  public async Task TestNullIfRoundTripAllSupportedTypes() {
    var allNull = new NullIfSamplesPacket {
        ExactFloat = null,
        NonNegativeFloat = null,
        NaNFloat = null,
        NaNDouble = null,
        EnumDefaultWire = null,
        EnumNarrowWire = null,
        TriStateBool = null,
        FalseSentinelBool = null,
        NarrowInt = null,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(allNull);

    var allPresent = new NullIfSamplesPacket {
        ExactFloat = 0f,
        NonNegativeFloat = 2.5f,
        NaNFloat = 3.25f,
        NaNDouble = -4.5,
        EnumDefaultWire = Slice4Enum.Active,
        EnumNarrowWire = Slice4Enum.Active,
        TriStateBool = false,
        FalseSentinelBool = true,
        NarrowInt = 42,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(allPresent);

    var triTrue = new NullIfSamplesPacket { TriStateBool = true };
    await BinarySchemaAssert.WritesAndReadsIdentically(triTrue);

    // Non-canonical negative float (-0.25f) matches IfCompare.Less(0f) -> null, then writes Sentinel (-1f).
    var ms = new MemoryStream();
    var bw = new SchemaBinaryWriter();
    bw.WriteSingle(1.5f);      // ExactFloat
    bw.WriteSingle(-0.25f);    // NonNegativeFloat -> < 0 -> null
    bw.WriteSingle(float.NaN); // NaNFloat -> null
    bw.WriteDouble(double.NaN);// NaNDouble -> null
    bw.WriteInt16(-1);         // EnumDefaultWire -> Invalid -> null
    bw.WriteUInt16(0xFFFF);    // EnumNarrowWire -> null
    bw.WriteByte(0xFF);        // TriStateBool -> null
    bw.WriteByte(0);           // FalseSentinelBool -> null
    bw.WriteSByte(-5);         // NarrowInt -> < 0 -> null
    bw.WriteInt32(-99);        // ReadOnlySentinel == null
    await bw.CompleteAndCopyToAsync(ms);
    ms.Position = 0;
    using (var br = new SchemaBinaryReader(ms)) {
      var read = br.ReadNew<NullIfSamplesPacket>();
      Assert.AreEqual(1.5f, read.ExactFloat);
      Assert.IsNull(read.NonNegativeFloat);
      Assert.IsNull(read.NaNFloat);
      Assert.IsNull(read.NaNDouble);
      Assert.IsNull(read.EnumDefaultWire);
      Assert.IsNull(read.EnumNarrowWire);
      Assert.IsNull(read.TriStateBool);
      Assert.IsNull(read.FalseSentinelBool);
      Assert.IsNull(read.NarrowInt);
    }

    await BinarySchemaAssert.WritesAndReadsIdenticallyNew(new ReadNewNullIfPacket(null, false));
    await BinarySchemaAssert.WritesAndReadsIdenticallyNew(new ReadNewNullIfPacket(7.5f, null));
  }

  [BinarySchema]
  public partial class ExtendedNullIfPacket : IBinaryConvertible {
    [NullIf('\0')]
    public char? OptChar { get; set; }

    [NullIf(ulong.MaxValue)]
    public ulong? OptUInt64 { get; set; }

    [NullIf(0)]
    public decimal? OptDec { get; set; }
  }

  [BinarySchema]
  public partial class NonBoolWIsNullWriterOnly : IBinarySerializable {
    [WIsNull(nameof(Tag))]
    public byte TagIsNullByte { get; private set; }

    [NullTerminated]
    public string? Tag { get; set; }

    public IntegerType DynNullWidth { get; set; }

    [IntegerFormat(nameof(DynNullWidth))]
    [WIsNull(nameof(Extra))]
    public uint ExtraIsNullDyn { get; private set; }

    public ushort? Extra { get; set; }
  }

  [Test]
  public async Task TestExtendedNullIfAndNonBoolWIsNullRoundTrip() {
    var srcNull = new ExtendedNullIfPacket {
        OptChar = null,
        OptUInt64 = null,
        OptDec = null,
    };
    var rtNull = await BinarySchemaAssert.WritesAndReadsIdentically(srcNull);
    Assert.IsNull(rtNull.OptChar);
    Assert.IsNull(rtNull.OptUInt64);
    Assert.IsNull(rtNull.OptDec);

    var srcFull = new ExtendedNullIfPacket {
        OptChar = 'Z',
        OptUInt64 = 12345678901234UL,
        OptDec = 19.95m,
    };
    var rtFull = await BinarySchemaAssert.WritesAndReadsIdentically(srcFull);
    Assert.AreEqual('Z', rtFull.OptChar);
    Assert.AreEqual(12345678901234UL, rtFull.OptUInt64);
    Assert.AreEqual(19.95m, rtFull.OptDec);

    var wNull = new NonBoolWIsNullWriterOnly {
        Tag = null,
        DynNullWidth = IntegerType.UInt16,
        Extra = null,
    };
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    wNull.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 1, 4, 0, 0, 0, 1, 0 }, bytes);
  }
}
