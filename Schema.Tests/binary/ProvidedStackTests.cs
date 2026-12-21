using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.testing;
using schema.util.asserts;

namespace schema.binary;

internal class ProvidedStackTests {
  private interface IVersion {
    int Version { get; }
  }

  private interface ISecretTag {
    string Tag { get; }
  }

  private sealed class SampleProvider(int version, string tag)
      : IVersion, ISecretTag {
    public int Version { get; } = version;
    public string Tag { get; } = tag;
  }

  [Test]
  public void TestReaderPushPopShadowingAndScopedRead() {
    using var br = new SchemaBinaryReader(new MemoryStream([1, 2, 3, 4]));

    Assert.IsFalse(br.TryGetProvided<IVersion>(out _));
    var emptyEx = Assert.Throws<InvalidOperationException>(
        () => br.GetProvided<IVersion>());
    StringAssert.Contains("(none)", emptyEx!.Message);

    var outer = new SampleProvider(1, "outer");
    var inner = new SampleProvider(2, "inner");

    br.PushProvided(outer);
    Assert.AreSame(outer, br.GetProvided<IVersion>());
    Assert.AreSame(outer, br.GetProvided<SampleProvider>());

    br.PushProvided(inner);
    br.ScopedRead(2, () => {
      Assert.AreSame(inner, br.GetProvided<IVersion>());
      Assert.AreEqual(2, br.GetProvided<IVersion>().Version);
    });

    br.PopProvided();
    Assert.AreSame(outer, br.GetProvided<IVersion>());

    br.PopProvided();
    Assert.IsFalse(br.TryGetProvided<IVersion>(out _));
    Assert.Throws<Asserts.AssertionException>(() => br.PopProvided());
  }

  [Test]
  public void TestExportedTypeFilteringAndMismatchValidation() {
    using var br = new SchemaBinaryReader(new MemoryStream([0]));
    var provider = new SampleProvider(42, "hidden");

    Assert.Throws<ArgumentException>(
        () => br.PushProvided(provider, typeof(IDisposable)));

    br.PushProvided(provider, typeof(IVersion));
    Assert.IsTrue(br.TryGetProvided<IVersion>(out var ver));
    Assert.AreEqual(42, ver!.Version);

    // ISecretTag is implemented on SampleProvider, but not exported via IVersion.
    Assert.IsFalse(br.TryGetProvided<ISecretTag>(out _));
    var missingEx = Assert.Throws<InvalidOperationException>(
        () => br.GetProvided<ISecretTag>());
    StringAssert.Contains("as " + typeof(IVersion).FullName, missingEx!.Message);

    br.PopProvided();
  }

  [Test]
  public async Task TestWriterSectionCapturesProvidedStackAcrossPop() {
    var bw = new SchemaBinaryWriter();
    var p1 = new SampleProvider(10, "p1");
    var p2 = new SampleProvider(20, "p2");

    bw.PushDeferredScope("Data");
    bw.PushProvided(p1);
    bw.PushProvided(p2, typeof(IVersion));

    bw.DeferTo("Data", innerBw => {
      Assert.AreSame(p2, innerBw.GetProvided<IVersion>());
      Assert.AreEqual(20, innerBw.GetProvided<IVersion>().Version);
      // p2 was exported only as IVersion, so ISecretTag falls through to p1!
      Assert.AreSame(p1, innerBw.GetProvided<ISecretTag>());
      innerBw.WriteByte((byte) innerBw.GetProvided<IVersion>().Version);
    });

    // Pop before emitting the section, simulating leaving child container's Write().
    bw.PopProvided();
    bw.PopProvided();
    Assert.IsFalse(bw.TryGetProvided<IVersion>(out _));

    bw.PopAndEmitDeferredScope("Data");

    // After section emit completes, the outer stack remains empty.
    Assert.IsFalse(bw.TryGetProvided<IVersion>(out _));

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 20 }, bytes);
  }

  private enum EnumA : sbyte {
    Zero = 0,
    NegOne = -1,
    AliasNegOne = -1,
  }

  private enum EnumB : ulong {
    Zero = 0,
    Large = 0xCAFEBABE12345678UL,
  }

  [Test]
  public void TestSchemaKeyIsolationAndZeroValueSafety() {
    Assert.AreEqual(default(SchemaKey), default(SchemaKey));
    Assert.AreNotEqual(default(SchemaKey), SchemaKey.From(EnumA.Zero));
    Assert.AreNotEqual(default(SchemaKey), SchemaKey.From(EnumB.Zero));
    Assert.AreNotEqual(SchemaKey.From(EnumA.Zero), SchemaKey.From(EnumB.Zero));
    Assert.AreNotEqual(SchemaKey.From(EnumA.Zero), SchemaKey.From("Zero"));
    Assert.AreNotEqual(SchemaKey.From(EnumA.Zero), SchemaKey.From("0"));
    Assert.AreEqual(SchemaKey.From(EnumA.NegOne), SchemaKey.From(EnumA.AliasNegOne));
    Assert.AreEqual(
        SchemaKey.From(EnumA.NegOne).GetHashCode(),
        SchemaKey.From(EnumA.AliasNegOne).GetHashCode());

    using var br = new SchemaBinaryReader(new MemoryStream([0]));
    var pDefault = new SampleProvider(1, "default");
    var pString = new SampleProvider(2, "str");
    var pEnumA = new SampleProvider(3, "enumA");
    var pEnumB = new SampleProvider(4, "enumB");
    var pNeg = new SampleProvider(5, "neg");
    var pLarge = new SampleProvider(6, "large");

    br.PushProvided(pDefault);
    br.PushProvidedKeyed(pString, typeof(IVersion), "Zero");
    br.PushProvidedKeyed(pEnumA, typeof(IVersion), EnumA.Zero);
    br.PushProvidedKeyed(pEnumB, typeof(IVersion), EnumB.Zero);
    br.PushProvidedKeyed(pNeg, typeof(IVersion), EnumA.NegOne);
    br.PushProvidedKeyed(pLarge, typeof(IVersion), EnumB.Large);

    Assert.AreSame(pDefault, br.GetProvided<IVersion>());
    Assert.AreSame(pString, br.GetProvided<IVersion>("Zero"));
    Assert.AreSame(pEnumA, br.GetProvided<IVersion, EnumA>(EnumA.Zero));
    Assert.AreSame(pEnumB, br.GetProvided<IVersion, EnumB>(EnumB.Zero));
    Assert.AreSame(pNeg, br.GetProvided<IVersion, EnumA>(EnumA.AliasNegOne));
    Assert.AreSame(pLarge, br.GetProvided<IVersion, EnumB>(EnumB.Large));
    Assert.IsFalse(br.TryGetProvided<ISecretTag, EnumA>(EnumA.Zero, out _));

    var ex = Assert.Throws<InvalidOperationException>(
        () => br.GetProvided<IVersion, EnumA>((EnumA) 9));
    StringAssert.Contains("EnumA", ex!.Message);
  }

  [Test]
  public void TestKeyedProvidedAndQueueOverloadsZeroAllocation() {
    using var br = new SchemaBinaryReader(new MemoryStream([0]));
    var p1 = new SampleProvider(1, "one");
    var p2 = new SampleProvider(2, "two");
    br.PushProvidedKeyed(p1, typeof(IVersion), EnumA.Zero);
    br.PushProvidedKeyed(p2, typeof(IVersion), "str");

    // Warmup JIT
    _ = br.TryGetProvided<IVersion, EnumA>(EnumA.Zero, out _);
    _ = br.TryGetProvided<IVersion>("str", out _);

    var before = GC.GetAllocatedBytesForCurrentThread();
    var ok = true;
    for (var i = 0; i < 1000; ++i) {
      ok &= br.TryGetProvided<IVersion, EnumA>(EnumA.Zero, out var v1) &&
            v1 != null &&
            v1.Version == 1;
      ok &= br.TryGetProvided<IVersion>("str", out var v2) &&
            v2 != null &&
            v2.Version == 2;
    }
    var after = GC.GetAllocatedBytesForCurrentThread();
    Assert.IsTrue(ok);
    Assert.AreEqual(before, after);
  }
}

