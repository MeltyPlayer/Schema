using System;
using System.IO;
using System.Text;

using NUnit.Framework;

using schema.util.asserts;

namespace schema.binary;

internal class SubreadTests {
  [Test]
  public void TestSubreadWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    br.Subread(
        50,
        () => {
          Assert.AreEqual(3, br.Position);
          Assert.AreEqual(53, br.Length);

          br.Position = 4;
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(53, br.Length);
        });

    Assert.AreEqual(53, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestSubreadWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    var returnValue = br.Subread(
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
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestSubreadAtWithoutLengthWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    br.SubreadAt(
        4,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(100, br.Length);
        });

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestSubreadAtWithLengthWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    br.SubreadAt(
        4,
        50,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(54, br.Length);
        });

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestSubreadAtWithoutLengthWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    var returnValue = br.SubreadAt(
        4,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(100, br.Length);
          return 123;
        });
    Assert.AreEqual(123, returnValue);

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestSubreadAtWithLengthWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    var returnValue = br.SubreadAt(
        4,
        50,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(54, br.Length);
          return 123;
        });
    Assert.AreEqual(123, returnValue);

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestReadBytesEnforcesSubreadBounds() {
    var data = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    br.SubreadAt(1, 3, () => {
      Span<byte> ok = stackalloc byte[3];
      br.ReadBytes(ok);
      CollectionAssert.AreEqual(new byte[] { 2, 3, 4 }, ok.ToArray());

      Assert.Throws<Asserts.AssertionException>(() => {
        Span<byte> pastEnd = stackalloc byte[1];
        br.ReadBytes(pastEnd);
      });
    });

    br.SubreadAt(2, 2, () => {
      Assert.Throws<Asserts.AssertionException>(() => {
        Span<byte> tooBig = stackalloc byte[4];
        br.ReadBytes(tooBig);
      });
    });
  }

  [Test]
  public void TestReadCharsEncodingEnforcesSubreadBoundsAndDoesNotReadGarbage() {
    var data = Encoding.UTF8.GetBytes("abcdefgh");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    br.SubreadAt(1, 3, () => {
      var chars = br.ReadChars(Encoding.UTF8, 2);
      CollectionAssert.AreEqual(new[] { 'b', 'c' }, chars);

      Assert.Throws<Asserts.AssertionException>(() => {
        br.ReadChars(Encoding.UTF8, 2);
      });
    });
  }
}