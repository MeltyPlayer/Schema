using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.util.asserts;

namespace build;

public partial class ReadNewAndRecordsBuildTests {
  [BinarySchema]
  [Assert(nameof(AreBoundsValid))]
  public partial record PositionalPacket(
      [property: WElementCountOf(nameof(PositionalPacket.Values))] int Count,
      [property: RElementCount(nameof(PositionalPacket.Count))] int[] Values,
      [property: CharCount(4)] string Tag,
      [property: Assert(nameof(PositionalPacket.IsPositive))] int Min,
      [property: ValidateRange(1, 1000)] int Max) : IBinaryConvertible<PositionalPacket> {
    private static bool IsPositive(int value) => value > 0;
    private bool AreBoundsValid() => this.Min <= this.Max;
  }

  [BinarySchema]
  [StructLayout(LayoutKind.Sequential, Pack = 1)]
  public readonly partial record struct PackedPoint3D(float X, float Y, float Z)
      : IBinaryConvertible<PackedPoint3D>;

  [BinarySchema]
  public partial record MixedInitAndListRecord(ushort Header)
      : IBinaryConvertible<MixedInitAndListRecord> {
    [RUntilEof]
    public List<int> Numbers { get; init; } = [];
  }

  [BinarySchema]
  public partial class ManualImmutableClass : IBinaryConvertible<ManualImmutableClass> {
    public int First { get; }
    [CharCount(3)]
    public string Code { get; }

    public ManualImmutableClass(int first, string code) {
      this.First = first;
      this.Code = code;
    }
  }

  [BinarySchema]
  public partial record ContextHeader(
      [property: ProvideToContext] int Version,
      int Flags) : IBinaryConvertible<ContextHeader>;

  [BinarySchema]
  public partial record ContextPayload(
      [property: InjectFromContext] int ParentVersion,
      int ScaledValue) : IBinaryConvertible<ContextPayload>;

  [BinarySchema]
  public partial record EnvelopeWithProvidedMember(
      [property: ProvideToContext] int Version,
      ContextPayload Child,
      [property: WElementCountOf(nameof(EnvelopeWithProvidedMember.Points))] byte PointCount,
      [property: RElementCount(nameof(EnvelopeWithProvidedMember.PointCount))] PackedPoint3D[] Points)
      : IBinaryConvertible<EnvelopeWithProvidedMember>;

  [BinarySchema]
  public partial class MutableSimplePacket : IBinaryConvertible {
    public uint Id { get; set; }
    [CharCount(4)]
    public string Name { get; set; } = "";
  }

  [BinarySchema]
  public partial class IgnoredRequiredContextPacket : IBinaryConvertible {
    [ProvideToContext]
    [schema.binary.attributes.Ignore]
    public required uint Version { get; init; }

    public uint Payload { get; set; }
  }

  [Test]
  public async Task TestIgnoredRequiredContextPacketReadWrite() {
    var src = new IgnoredRequiredContextPacket { Version = 2, Payload = 42 };
    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;
    using var br = new SchemaBinaryReader(ms);
    var dst = new IgnoredRequiredContextPacket { Version = 2 };
    dst.Read(br);
    Assert.AreEqual(42u, dst.Payload);
  }

  [Test]
  public async Task TestPositionalRecordRoundTripAndValidation() {
    var src = new PositionalPacket(3, [10, 20, 30], "TEST", 5, 500);
    var dst = await BinarySchemaAssert.WritesAndReadsIdenticallyNew(src);
    Assert.AreEqual(src.Count, dst.Count);
    CollectionAssert.AreEqual(src.Values, dst.Values);
    Assert.AreEqual(src.Tag, dst.Tag);
    Assert.AreEqual(src.Min, dst.Min);
    Assert.AreEqual(src.Max, dst.Max);

    var badBounds = new PositionalPacket(1, [7], "BAD!", 50, 10);
    Assert.Throws<Asserts.AssertionException>(
        () => badBounds.Write(new SchemaBinaryWriter()));
  }

  [Test]
  public async Task TestReadOnlyRecordStructRoundTrip() {
    var pt = new PackedPoint3D(1.25f, -3.5f, 9.0f);
    var dst = await BinarySchemaAssert.WritesAndReadsIdenticallyNew(pt);
    Assert.AreEqual(pt, dst);
  }

  [Test]
  public async Task TestMixedInitPropertiesAndManualImmutableClass() {
    var mixed = new MixedInitAndListRecord(0x1234) { Numbers = [11, 22, 33, 44] };
    var dstMixed = await BinarySchemaAssert.WritesAndReadsIdenticallyNew(mixed);
    Assert.AreEqual(mixed.Header, dstMixed.Header);
    CollectionAssert.AreEqual(mixed.Numbers, dstMixed.Numbers);

    var manual = new ManualImmutableClass(99, "XYZ");
    var dstManual = await BinarySchemaAssert.WritesAndReadsIdenticallyNew(manual);
    Assert.AreEqual(manual.First, dstManual.First);
    Assert.AreEqual(manual.Code, dstManual.Code);
  }

  [Test]
  public async Task TestProvideInjectAndNestedImmutableRecords() {
    var envelope = new EnvelopeWithProvidedMember(
        7,
        new ContextPayload(7, 42),
        2,
        [
            new PackedPoint3D(1, 2, 3),
            new PackedPoint3D(4, 5, 6),
        ]);
    var dst = await BinarySchemaAssert.WritesAndReadsIdenticallyNew(envelope);
    Assert.AreEqual(envelope.Version, dst.Version);
    Assert.AreEqual(7, dst.Child.ParentVersion);
    Assert.AreEqual(42, dst.Child.ScaledValue);
    Assert.AreEqual(envelope.Points.Length, dst.Points.Length);
    Assert.IsTrue(envelope.Points.SequenceEqual(dst.Points));
  }

  [BinarySchema]
  [ProvideToContext]
  public partial class ContextLengthParent : IBinaryConvertible {
    [WElementCountOf(nameof(Child.Values))]
    public uint Count { get; private set; }

    public ContextLengthChild Child { get; } = new();
  }

  [BinarySchema]
  public partial class ContextLengthChild : IBinaryConvertible {
    [InjectFromContext]
    public ContextLengthParent Parent { get; set; } = null!;

    [RElementCount(nameof(Parent.Count))]
    public ushort[] Values { get; set; } = [];
  }

  [Test]
  public void TestMutableClassDirectStaticReadNewWrapper() {
    var src = new MutableSimplePacket { Id = 0xCAFEBABEU, Name = "ABCD" };
    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);

    using var br = new SchemaBinaryReader(ms.ToArray());
    var dst = MutableSimplePacket.ReadNew(br);
    Assert.AreEqual(src.Id, dst.Id);
    Assert.AreEqual(src.Name, dst.Name);
  }

  [BinarySchema]
  public partial class PrimaryCtorClass(int id, string tag)
      : IBinaryConvertible<PrimaryCtorClass> {
    public int Id { get; init; } = id;

    [CharCount(4)]
    public string Tag { get; init; } = tag;
  }

  [BinarySchema]
  public partial struct PrimaryCtorStruct(
      ushort a,
      byte b) : IBinaryConvertible<PrimaryCtorStruct> {
    public ushort A { get; init; } = a;
    public byte B { get; init; } = b;
  }

  [BinarySchema]
  public partial class BaseWithInitProp : IBinaryConvertible {
    public uint Magic { get; init; }
  }

  [BinarySchema]
  public sealed partial class DerivedFromInitBase : BaseWithInitProp {
    public byte Value { get; set; }
  }

  [BinarySchema]
  public partial record ReadNewEdgeCasesPacket(
      uint Header,
      [property: RPosition] long ExpectedAfterHeader,
      byte TagLen,
      [property: WElementCountOf(nameof(ReadNewEdgeCasesPacket.Values))] byte ValueCount)
      : IBinaryConvertible<ReadNewEdgeCasesPacket> {
    public long ExpectedAfterHeader { get; } = ExpectedAfterHeader;

    [RElementCount(nameof(ValueCount))]
    public int[] Values { get; init; } = [];

    [WElementCountOf(nameof(InlineSwitchStrings))]
    public byte SwitchCount { get; init; }

    [RElementCount(nameof(SwitchCount))]
    [SwitchOnElements(IntegerType.Byte)]
    [SwitchCase(1, typeof(string))]
    [RCharCount(nameof(TagLen))]
    public string[] InlineSwitchStrings { get; init; } = [];
  }

  [BinarySchema]
  public sealed partial class ReadNewPositionAndPtrsPacket : IBinaryConvertible<ReadNewPositionAndPtrsPacket> {
    public uint Header { get; init; }

    [RPosition]
    public long Four { get; } = 4;

    public IntegerType CountWidth { get; init; }

    [ElementCount(IntegerType.Byte)]
    [IntegerFormat(nameof(CountWidth))]
    public System.Collections.Immutable.ImmutableArray<int> Items { get; init; } =
        System.Collections.Immutable.ImmutableArray<int>.Empty;

    public byte TagLen { get; init; }

    [PointersToElements(IntegerType.UInt32)]
    [UntilSentinel(0)]
    [RCharCount(nameof(TagLen))]
    public List<string> PtrStrings { get; init; } = [];
  }

  [BinarySchema]
  public sealed partial class ReadOnlyImmVecPacket : IBinaryConvertible {
    public NumberType VecFmt { get; set; }

    [NumberFormat(nameof(VecFmt))]
    public System.Collections.Immutable.ImmutableArray<System.Numerics.Vector3> ReadOnlyVecs { get; } =
        [new System.Numerics.Vector3(1f, 2f, 3f)];
  }

  [Test]
  public async Task TestInjectFromContextWithWElementCountOfCounterpart() {
    var doc = new ContextLengthParent();
    doc.Child.Values = [10, 20, 30];
    await BinarySchemaAssert.WritesAndReadsIdentically(doc);
  }

  [Test]
  public async Task TestPrimaryCtorsInheritedInitAndReadNewFixesRoundTrip() {
    var pClass = new PrimaryCtorClass(123456, "ABCD");
    var rtClass = await BinarySchemaAssert.WritesAndReadsIdenticallyNew(pClass);
    Assert.AreEqual(pClass.Id, rtClass.Id);
    Assert.AreEqual(pClass.Tag, rtClass.Tag);

    var pStruct = new PrimaryCtorStruct(0xBEEF, 0x42);
    var rtStruct = await BinarySchemaAssert.WritesAndReadsIdenticallyNew(pStruct);
    Assert.AreEqual(pStruct.A, rtStruct.A);
    Assert.AreEqual(pStruct.B, rtStruct.B);

    var derived = new DerivedFromInitBase { Magic = 0x11223344u, Value = 0x77 };
    using (var bwDerived = new SchemaBinaryWriter()) {
      derived.Write(bwDerived);
      var rawDerived = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwDerived);
      using var brDerived = new SchemaBinaryReader(rawDerived);
      var rtDerived = DerivedFromInitBase.ReadNew(brDerived);
      Assert.AreEqual(derived.Magic, rtDerived.Magic);
      Assert.AreEqual(derived.Value, rtDerived.Value);
    }

    var edge = new ReadNewEdgeCasesPacket(0xAABBCCDDu, 4, 3, 2) {
        Values = [10, -20],
        SwitchCount = 2,
        InlineSwitchStrings = ["foo", "bar"],
    };
    var rtEdge = await BinarySchemaAssert.WritesAndReadsIdenticallyNew(edge);
    Assert.AreEqual(edge.Header, rtEdge.Header);
    CollectionAssert.AreEqual(edge.Values, rtEdge.Values);
    CollectionAssert.AreEqual(edge.InlineSwitchStrings, rtEdge.InlineSwitchStrings);

    var ptrPacket = new ReadNewPositionAndPtrsPacket {
        Header = 0xDEADBEEFu,
        CountWidth = IntegerType.UInt16,
        Items = [5, 6, 7],
        TagLen = 3,
        PtrStrings = ["one", "two"],
    };
    // Build and verify ReadNew compiles and round-trips (pointer table followed by string pool)
    using (var bw = new SchemaBinaryWriter()) {
      ptrPacket.Write(bw);
      var raw = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
      using var br = new SchemaBinaryReader(raw);
      var rtPtr = ReadNewPositionAndPtrsPacket.ReadNew(br);
      Assert.AreEqual(ptrPacket.Header, rtPtr.Header);
      CollectionAssert.AreEqual(ptrPacket.Items.ToArray(), rtPtr.Items.ToArray());
      CollectionAssert.AreEqual(ptrPacket.PtrStrings, rtPtr.PtrStrings);
    }

    var roVec = new ReadOnlyImmVecPacket { VecFmt = NumberType.Half };
    await BinarySchemaAssert.WritesAndReadsIdentically(roVec);
  }

  [BinarySchema]
  public partial record GenericClassReadNewWrapper<T>(T Data) : IBinaryConvertible<GenericClassReadNewWrapper<T>>
      where T : IBinaryConvertible, new();

  [BinarySchema]
  public sealed partial class GenericInnerBox : IBinaryConvertible {
    public int Code { get; set; }
  }

  [BinarySchema]
  public readonly partial struct ParameterizedCtorPoint : IBinaryDeserializable<ParameterizedCtorPoint> {
    public int X { get; }
    public int Y { get; }

    public ParameterizedCtorPoint(int x, int y) {
      this.X = x;
      this.Y = y;
    }
  }

  [BinarySchema]
  public sealed partial class ReadNewWithGetterOnlyMutableSeqs(int header, int fixedCount)
      : IBinaryDeserializable<ReadNewWithGetterOnlyMutableSeqs> {
    public int Header { get; } = header;

    public int FixedCount { get; } = fixedCount;

    [RElementCount(nameof(FixedCount))]
    public List<int> FixedList { get; } = [];

    [RUntilEof]
    public List<byte> Tail { get; } = [];
  }

  [Test]
  public async Task TestGenericReadNewStructParameterizedCtorAndGetterOnlyMutableSeqs() {
    var genericSrc = new GenericClassReadNewWrapper<GenericInnerBox>(new GenericInnerBox { Code = 42 });
    using (var bw = new SchemaBinaryWriter()) {
      genericSrc.Write(bw);
      var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
      using var br = new SchemaBinaryReader(bytes);
      var genericDst = GenericClassReadNewWrapper<GenericInnerBox>.ReadNew(br);
      Assert.AreEqual(42, genericDst.Data.Code);
    }

    using var ptBr = new SchemaBinaryReader([1, 0, 0, 0, 2, 0, 0, 0]);
    var pt = ParameterizedCtorPoint.ReadNew(ptBr);
    Assert.AreEqual(1, pt.X);
    Assert.AreEqual(2, pt.Y);

    using var seqBr = new SchemaBinaryReader([9, 0, 0, 0, 2, 0, 0, 0, 10, 0, 0, 0, 20, 0, 0, 0, 0xAA, 0xBB]);
    var seqDst = ReadNewWithGetterOnlyMutableSeqs.ReadNew(seqBr);
    Assert.AreEqual(9, seqDst.Header);
    Assert.AreEqual(2, seqDst.FixedCount);
    CollectionAssert.AreEqual(new[] { 10, 20 }, seqDst.FixedList);
    CollectionAssert.AreEqual(new byte[] { 0xAA, 0xBB }, seqDst.Tail);
  }
}

