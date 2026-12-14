using NUnit.Framework;

namespace schema.binary;

internal class ScopedReadLocalSpaceTests {
  [Test]
  public void TestScopedReadWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 2;
    br.PushBasePositionScope();

    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(98, br.Length);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);

    br.ScopedRead(
        50,
        () => {
          Assert.AreEqual(3, br.Position);
          Assert.AreEqual(53, br.Length);

          br.Position = 4;
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(53, br.Length);
        });

    Assert.AreEqual(53, br.Position);
    Assert.AreEqual(98, br.Length);
  }

  [Test]
  public void TestScopedReadWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 2;
    br.PushBasePositionScope();

    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(98, br.Length);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);

    var returnValue = br.ScopedRead(
        50,
        () => {
          Assert.AreEqual(3, br.Position);
          Assert.AreEqual(53, br.Length);

          br.Position = 4;
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(53, br.Length);

          return 123;
        });
    Assert.AreEqual(123, returnValue);

    Assert.AreEqual(53, br.Position);
    Assert.AreEqual(98, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithoutLengthWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 2;
    br.PushBasePositionScope();

    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(98, br.Length);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);

    br.ScopedReadAt(
        4,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(98, br.Length);
        });

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(98, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithLengthWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 2;
    br.PushBasePositionScope();

    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(98, br.Length);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);

    br.ScopedReadAt(
        4,
        50,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(54, br.Length);
        });

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(98, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithoutLengthWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 2;
    br.PushBasePositionScope();

    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(98, br.Length);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);

    var returnValue = br.ScopedReadAt(
        4,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(98, br.Length);
          return 123;
        });
    Assert.AreEqual(123, returnValue);

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(98, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithLengthWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 2;
    br.PushBasePositionScope();

    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(98, br.Length);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);

    var returnValue = br.ScopedReadAt(
        4,
        50,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(54, br.Length);
          return 123;
        });
    Assert.AreEqual(123, returnValue);

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(98, br.Length);
  }
}