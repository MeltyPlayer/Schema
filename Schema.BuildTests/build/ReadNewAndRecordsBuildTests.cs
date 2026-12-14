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
    [WElementCountOf($"{nameof(ContextLengthParent.Child)}.{nameof(ContextLengthChild.Values)}")]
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

  [Test]
  public async Task TestInjectFromContextWithWElementCountOfCounterpart() {
    var doc = new ContextLengthParent();
    doc.Child.Values = [10, 20, 30];
    await BinarySchemaAssert.WritesAndReadsIdentically(doc);
  }
}

