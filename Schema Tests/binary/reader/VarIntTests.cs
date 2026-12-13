using System;
using System.IO;

using NUnit.Framework;


namespace schema.binary.reader;

internal class VarIntTests {
  [Test]
  public void TestZigZag32EncodingAndRoundTrip() {
    int[] values = [0, -1, 1, -2, 2, -64, 63, -65, 64, -8192, 8191, int.MinValue, int.MaxValue];

    var bw = new SchemaBinaryWriter();
    bw.WriteZigZag32s(values);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();

    // Spot-check canonical zigzag varint wire encoding for 0 -> 0x00, -1 -> 0x01, 1 -> 0x02, -2 -> 0x03.
    Assert.AreEqual(0x00, bytes[0]);
    Assert.AreEqual(0x01, bytes[1]);
    Assert.AreEqual(0x02, bytes[2]);
    Assert.AreEqual(0x03, bytes[3]);

    using var br = new SchemaBinaryReader(bytes);
    foreach (var expected in values) {
      Assert.IsTrue(br.TryPeekZigZag32(out var peeked));
      Assert.AreEqual(expected, peeked);
      Assert.AreEqual(expected, br.PeekZigZag32());
      br.AssertZigZag32(expected);
    }

    Assert.IsFalse(br.TryPeekZigZag32(out _));
    Assert.IsFalse(br.TryReadZigZag32(out _));

    br.Position = 0;
    CollectionAssert.AreEqual(values, br.ReadZigZag32s(values.Length));
  }

  [Test]
  public void TestZigZag64EncodingAndRoundTrip() {
    long[] values = [0, -1, 1, -2, 2, int.MinValue, int.MaxValue, -1000000000000L, 1000000000000L, long.MinValue, long.MaxValue];

    var bw = new SchemaBinaryWriter();
    bw.WriteZigZag64s(values);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    var bytes = ms.ToArray();

    using var br = new SchemaBinaryReader(bytes);
    foreach (var expected in values) {
      Assert.IsTrue(br.TryPeekZigZag64(out var peeked));
      Assert.AreEqual(expected, peeked);
      Assert.AreEqual(expected, br.PeekZigZag64());
      br.AssertZigZag64(expected);
    }

    Assert.IsFalse(br.TryPeekZigZag64(out _));
    Assert.IsFalse(br.TryReadZigZag64(out _));

    br.Position = 0;
    CollectionAssert.AreEqual(values, br.ReadZigZag64s(values.Length));
  }

  [Test]
  public void TestZigZag32ThrowsOn33BitOverflow() {
    // 6-byte LEB128 > uint.MaxValue
    byte[] tooBig = [0x80, 0x80, 0x80, 0x80, 0x10];
    using var br = new SchemaBinaryReader(tooBig);
    Assert.Throws<OverflowException>(() => br.ReadZigZag32());
    br.Position = 0;
    Assert.IsFalse(br.TryReadZigZag32(out _));
  }
}

