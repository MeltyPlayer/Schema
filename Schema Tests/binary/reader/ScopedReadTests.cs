using System;
using System.IO;
using System.Text;

using NUnit.Framework;

using schema.util.asserts;

namespace schema.binary;

internal class ScopedReadTests {
  [Test]
  public void TestScopedReadWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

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
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestScopedReadWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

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
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithoutLengthWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    br.ScopedReadAt(
        4,
        () => {
          Assert.AreEqual(4, br.Position);
          Assert.AreEqual(100, br.Length);
        });

    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestScopedReadAtWithLengthWithoutReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    br.ScopedReadAt(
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
  public void TestScopedReadAtWithoutLengthWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

    var returnValue = br.ScopedReadAt(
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
  public void TestScopedReadAtWithLengthWithReturn() {
    using var br = new SchemaBinaryReader(new byte[100]);

    br.Position = 3;
    Assert.AreEqual(3, br.Position);
    Assert.AreEqual(100, br.Length);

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
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestReadBytesEnforcesScopedReadBounds() {
    var data = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    br.ScopedReadAt(1, 3, () => {
      Span<byte> ok = stackalloc byte[3];
      br.ReadBytes(ok);
      CollectionAssert.AreEqual(new byte[] { 2, 3, 4 }, ok.ToArray());

      Assert.Throws<Asserts.AssertionException>(() => {
        Span<byte> pastEnd = stackalloc byte[1];
        br.ReadBytes(pastEnd);
      });
    });

    br.ScopedReadAt(2, 2, () => {
      Assert.Throws<Asserts.AssertionException>(() => {
        Span<byte> tooBig = stackalloc byte[4];
        br.ReadBytes(tooBig);
      });
    });
  }

  [Test]
  public void TestReadCharsEncodingEnforcesScopedReadBoundsAndDoesNotReadGarbage() {
    var data = Encoding.UTF8.GetBytes("abcdefgh");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    br.ScopedReadAt(1, 3, () => {
      var chars = br.ReadChars(Encoding.UTF8, 2);
      CollectionAssert.AreEqual(new[] { 'b', 'c' }, chars);

      Assert.Throws<Asserts.AssertionException>(() => {
        br.ReadChars(Encoding.UTF8, 2);
      });
    });
  }

  [Test]
  public void TestScopedReadAtEnforcesPrimitiveBoundsAndRestoresOnException() {
    var data = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
    using var br = new SchemaBinaryReader(new MemoryStream(data), Endianness.LittleEndian);

    br.Position = 1;
    Assert.Throws<Asserts.AssertionException>(() => {
      br.ScopedReadAt(2, 2, () => {
        br.ReadInt32(); // tries to read 4 bytes in a 2-byte scope
      });
    });

    Assert.AreEqual(1, br.Position);
    Assert.AreEqual(8, br.Length);

    br.Position = 5;
    br.PushPositionScope();
    br.ScopedReadAt(-3, 2, () => {
      Assert.AreEqual(-3, br.Position);
      Assert.AreEqual(-1, br.Length);
      Assert.AreEqual(0x0403, br.ReadUInt16());
    });
    br.PopPositionScope();
  }
}