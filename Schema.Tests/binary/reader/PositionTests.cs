using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.testing;
using schema.util.streams;


namespace schema.binary;

public class PositionTests {
  [Test]
  public void TestNestedSpaces() {
    var data = new byte[100];
    var ms = new MemoryStream(data);
    using var br = new SchemaBinaryReader(ms);
    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(100, br.Length);

    br.Position = 5;
    Assert.AreEqual(5, br.Position);
    Assert.AreEqual(100, br.Length);

    br.PushBasePositionScope();
    {
      Assert.AreEqual(0, br.Position);
      Assert.AreEqual(95, br.Length);

      br.Position = 5;
      Assert.AreEqual(5, br.Position);
      Assert.AreEqual(95, br.Length);

      br.PushBasePositionScope();
      {
        Assert.AreEqual(0, br.Position);
        Assert.AreEqual(90, br.Length);

        br.Position = 5;
        Assert.AreEqual(5, br.Position);
        Assert.AreEqual(90, br.Length);
      }
      br.PopBasePositionScope();
      Assert.AreEqual(10, br.Position);
      Assert.AreEqual(95, br.Length);
    }
    br.PopBasePositionScope();
    Assert.AreEqual(15, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestNestedPointer() {
    var data = new byte[100];
    var ms = new MemoryStream(data);
    using var br = new SchemaBinaryReader(ms);
    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(100, br.Length);

    br.Position = 5;
    Assert.AreEqual(5, br.Position);
    Assert.AreEqual(100, br.Length);

    br.PushBasePositionScope();
    {
      Assert.AreEqual(0, br.Position);
      Assert.AreEqual(95, br.Length);

      br.Position = 3;
      Assert.AreEqual(3, br.Position);
      Assert.AreEqual(95, br.Length);

      br.ScopedReadAt(
          4,
          50,
          () => {
            Assert.AreEqual(4, br.Position);
            Assert.AreEqual(54, br.Length);
          });
      Assert.AreEqual(3, br.Position);
    }
    br.PopBasePositionScope();

    Assert.AreEqual(8, br.Position);
    Assert.AreEqual(100, br.Length);
  }

  [Test]
  public void TestAlign() {
    using var br = new SchemaBinaryReader(new MemoryStream(100));
    Assert.AreEqual(0, br.Position);

    br.Align(4);
    Assert.AreEqual(0, br.Position);

    br.Position = 1;
    br.Align(4);
    Assert.AreEqual(4, br.Position);
  }

  [Test]
  public void TestAssertPosition() {
    using var br = new SchemaBinaryReader(new MemoryStream(5));

    br.Position = 0;
    Assert.That(() => br.AssertPosition(5), Throws.Exception);

    br.Position = 5;
    Assert.That(() => br.AssertPosition(5), Throws.Nothing);
  }

  [Test]
  public void TestAssertEofThrowsPastEnd() {
    using var br = new SchemaBinaryReader(new MemoryStream());
    Assert.That(br.AssertNotEof, Throws.Exception);
  }

  [Test]
  public void TestAlignThrowsOnZeroAndNormalizesNegativePosition() {
    var ms = new MemoryStream(new byte[32]);
    using var br = new SchemaBinaryReader(ms);

    Assert.Throws<ArgumentOutOfRangeException>(() => br.Align(0));

    br.Position = 10;
    br.PushBasePositionScope();
    br.Position = -3; // absolute 7
    br.Align(4);      // aligns local -3 -> 0 (absolute 10)
    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(10, br.GetAbsolutePosition());
  }

  [Test]
  public async Task TestWriterAlignRespectsPositionScope() {
    var bw = new SchemaBinaryWriter();
    bw.WriteByte(0xAA); // absolute 1
    bw.PushBasePositionScope();
    bw.WriteByte(0xBB); // local 1, absolute 2
    bw.Align(4);        // local 1 -> 4, writes 3 zero bytes
    Assert.AreEqual(4, bw.GetLocalPosition());
    Assert.Throws<ArgumentOutOfRangeException>(() => bw.Align(0));
    bw.WriteByte(0xCC);
    bw.PopBasePositionScope();

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 0xAA, 0xBB, 0, 0, 0, 0xCC }, bytes);
  }

  [Test]
  public void TestNullByteArrayBackwardSeekBelowScopeAndReadToEndAtEof() {
    Assert.Throws<ArgumentNullException>(() => _ = new SchemaBinaryReader((byte[]) null!));

    using var br = new SchemaBinaryReader(new byte[] { 1, 2, 3, 4, 5, 6 });
    br.ScopedReadAt(2, 3, () => {
      Assert.Throws<ArgumentOutOfRangeException>(() => br.Position = 1);
      br.Position = 5;
      Assert.AreEqual(0, br.ReadToEnd().Length);
    });
  }

  [Test]
  public void TestReaderPositionScopesAndGuards() {
    using var br = new SchemaBinaryReader(new MemoryStream(new byte[64]));
    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(0, br.GetAbsolutePosition());
    Assert.AreEqual(64, br.Length);

    br.Position = 10;
    br.PushBasePositionScope();
    Assert.AreEqual(10, br.GetAbsolutePosition());
    Assert.AreEqual(0, br.Position);
    Assert.AreEqual(54, br.Length);

    br.ScopedReadAt(4, 20, () => {
      Assert.AreEqual(4, br.Position);
      Assert.AreEqual(14, br.GetAbsolutePosition());
      Assert.Throws<ArgumentOutOfRangeException>(() => br.Position = -7);
    });

    Assert.Throws<ArgumentOutOfRangeException>(() => br.ScopedReadAt(-20, 5, () => { }));
    Assert.Throws<ArgumentOutOfRangeException>(() => br.ScopedReadAt(0, -1, () => { }));
    br.PopBasePositionScope();
    Assert.AreEqual(10, br.GetAbsolutePosition());
  }
}