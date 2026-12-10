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

    bw.PushSectionScope("Data");
    bw.PushProvided(p1);
    bw.PushProvided(p2, typeof(IVersion));

    bw.AddToSection("Data", innerBw => {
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

    bw.PopAndEmitSectionScope("Data");

    // After section emit completes, the outer stack remains empty.
    Assert.IsFalse(bw.TryGetProvided<IVersion>(out _));

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 20 }, bytes);
  }
}

