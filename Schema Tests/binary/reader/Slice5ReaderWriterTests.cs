using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.testing;
using schema.util.asserts;


namespace schema.binary;

internal class Slice5ReaderWriterTests {
  private sealed class ChunkedMemoryStream(byte[] data, int maxChunkSize)
      : MemoryStream(data) {
    public override int Read(byte[] buffer, int offset, int count)
      => base.Read(buffer, offset, Math.Min(count, maxChunkSize));

    public override int Read(Span<byte> buffer)
      => base.Read(buffer.Slice(0, Math.Min(buffer.Length, maxChunkSize)));
  }

  [Test]
  public void TestReadUpToCharSpanStopsAtTerminator() {
    var data = Encoding.ASCII.GetBytes("hello,world;rest");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    Assert.AreEqual("hello", br.ReadUpTo([',', ';']));
    Assert.AreEqual("world", br.ReadUpTo([',', ';']));
    Assert.AreEqual("rest", br.ReadUpTo([',', ';']));
  }

  [Test]
  public void TestReadUpToEncodedCharSpanStopsAtTerminator() {
    var data = Encoding.UTF8.GetBytes("こんにちは,世界;終わり");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    Assert.AreEqual("こんにちは", br.ReadUpTo(Encoding.UTF8, [',', ';']));
    Assert.AreEqual("世界", br.ReadUpTo(Encoding.UTF8, [',', ';']));
    Assert.AreEqual("終わり", br.ReadUpTo(Encoding.UTF8, [',', ';']));
  }

  [Test]
  public void TestReadUpToStringSpanHandlesPartialMatchesAndIndices() {
    var data = Encoding.ASCII.GetBytes("a\rb--foobaz!end");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    Assert.AreEqual("a\rb--", br.ReadUpTo(["\r\n", "foobaz"]));
    Assert.AreEqual("!end", br.ReadUpTo(["foobar", "foobaz"]));
  }

  [Test]
  public void TestReadUpToEncodedStringSpanHandlesPartialMatchesAndEof() {
    var data = Encoding.UTF8.GetBytes("line\r1--END_tail\r");
    using var br = new SchemaBinaryReader(new MemoryStream(data));

    Assert.AreEqual("line\r1--", br.ReadUpTo(Encoding.UTF8, ["\r\n", "END_"]));
    Assert.AreEqual("tail\r", br.ReadUpTo(Encoding.UTF8, ["\r\n", "END_"]));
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

  [Test]
  public void TestReadBytesUsesReadExactlyOnChunkedStream() {
    var expected = new byte[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 };
    using var chunked = new ChunkedMemoryStream(expected, 2);
    using var br = new SchemaBinaryReader(chunked);

    var actual = br.ReadBytes(expected.Length);
    CollectionAssert.AreEqual(expected, actual);
  }

  [Test]
  public async Task TestWriteStringWithExactLengthMultibytePaddingAndTruncation() {
    var bw = new SchemaBinaryWriter();
    // "你好世界" is 12 UTF-8 bytes; truncating to 10 bytes fits 3 chars (9 bytes) + 1 null byte.
    bw.WriteStringWithExactLength(StringEncodingType.UTF8, "你好世界", 10);
    // "Hi" is 4 UTF-16 LE bytes; padded to 8 bytes with 4 zero bytes.
    bw.WriteStringWithExactLength(StringEncodingType.UTF16, "Hi", 8);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(18, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual("你好世", br.ReadString(StringEncodingType.UTF8, 10));
    Assert.AreEqual("Hi", br.ReadString(StringEncodingType.UTF16, 8));
  }

  [Test]
  public async Task TestLargeStringsAvoidStackOverflow() {
    var largeAscii = new string('A', 2048);
    var largeUtf8 = new string('你', 600); // 1800 UTF-8 bytes

    var bw = new SchemaBinaryWriter();
    bw.WriteString(StringEncodingType.ASCII, largeAscii);
    bw.WriteStringWithExactLength(StringEncodingType.UTF8, largeUtf8, 2048);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    Assert.AreEqual(2048 + 2048, bytes.Length);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    Assert.AreEqual(largeAscii, br.ReadString(2048));
    Assert.AreEqual(largeUtf8, br.ReadString(StringEncodingType.UTF8, 2048));
  }
}

