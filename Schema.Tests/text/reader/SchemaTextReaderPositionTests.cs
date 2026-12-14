using System.IO;
using System.Text;

using NUnit.Framework;


namespace schema.text.reader;

internal class SchemaTextReaderPositionTests {
  [Test]
  public void TestGetPositions() {
    using var tr = new SchemaTextReader("abc");

    Assert.AreEqual(0, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);

    Assert.AreEqual('a', tr.ReadChar());
    Assert.AreEqual(2, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(1, tr.IndexInLine);
  }

  [Test]
  public void TestGetPositionsWithTabs() {
    using var tr = new SchemaTextReader("\t1\t");

    Assert.AreEqual(0, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);

    Assert.AreEqual('\t', tr.ReadChar());
    Assert.AreEqual(2, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(4, tr.IndexInLine);

    Assert.AreEqual('1', tr.ReadChar());
    Assert.AreEqual(4, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(5, tr.IndexInLine);

    Assert.AreEqual('\t', tr.ReadChar());
    Assert.AreEqual(6, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(8, tr.IndexInLine);
  }

  [Test]
  public void TestGetPositionsAcrossLines() {
    using var tr = new SchemaTextReader("ab\n12\nfoo");

    Assert.AreEqual(0, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);

    Assert.AreEqual('a', tr.ReadChar());
    Assert.AreEqual(2, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(1, tr.IndexInLine);

    Assert.AreEqual('b', tr.ReadChar());
    Assert.AreEqual(4, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(2, tr.IndexInLine);

    Assert.AreEqual('\n', tr.ReadChar());
    Assert.AreEqual(6, tr.Position);
    Assert.AreEqual(1, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);

    Assert.AreEqual('1', tr.ReadChar());
    Assert.AreEqual(8, tr.Position);
    Assert.AreEqual(1, tr.LineNumber);
    Assert.AreEqual(1, tr.IndexInLine);

    Assert.AreEqual('2', tr.ReadChar());
    Assert.AreEqual(10, tr.Position);
    Assert.AreEqual(1, tr.LineNumber);
    Assert.AreEqual(2, tr.IndexInLine);

    Assert.AreEqual('\n', tr.ReadChar());
    Assert.AreEqual(12, tr.Position);
    Assert.AreEqual(2, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);
  }

  [Test]
  public void TestGetPositionsAcrossLinesWhenReadingMultiple() {
    using var tr = new SchemaTextReader("abc\n\t1\t23\nfoo");

    Assert.AreEqual(0, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);

    Assert.AreEqual("abc", tr.ReadString(3));
    Assert.AreEqual(6, tr.Position);
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(3, tr.IndexInLine);

    Assert.AreEqual("\n", tr.ReadString(1));
    Assert.AreEqual(8, tr.Position);
    Assert.AreEqual(1, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);

    Assert.AreEqual("\t1\t23", tr.ReadString(5));
    Assert.AreEqual(18, tr.Position);
    Assert.AreEqual(1, tr.LineNumber);
    Assert.AreEqual(10, tr.IndexInLine);

    Assert.AreEqual("\n", tr.ReadString(1));
    Assert.AreEqual(20, tr.Position);
    Assert.AreEqual(2, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);

    Assert.AreEqual("foo", tr.ReadString(3));
    Assert.AreEqual(26, tr.Position);
    Assert.AreEqual(2, tr.LineNumber);
    Assert.AreEqual(3, tr.IndexInLine);
  }

  [Test]
  public void TestLength() {
    using var tr = new SchemaTextReader("abc");
    Assert.AreEqual(6, tr.Length);
  }

  [Test]
  public void TestPeekCacheClearedOnPositionSetAndAdvanceIfTrueRollback() {
    using var tr = new SchemaTextReader("abc");

    Assert.IsFalse(tr.Matches('z')); // populates peekedChar_ = 'a'
    Assert.AreEqual(0, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);

    tr.Position = 2; // now pointing at 'b'
    Assert.IsTrue(tr.Matches('b')); // consumes 'b', now pointing at 'c' (pos 4)

    tr.AdvanceIfTrue(r => {
      r.Position = 0;
      Assert.IsFalse(r.Matches('z')); // caches 'a' at pos 0
      return false;
    });
    // Rolled back to pos 4 ('c'): cached 'a' from pos 0 must have been invalidated.
    Assert.IsTrue(tr.Matches('c'));
  }

  [Test]
  public void TestMatchesAtEofReturnsFalseAndReadArgumentsRewindsUtf16() {
    using var tr = new SchemaTextReader("foo)bar");
    CollectionAssert.AreEqual(new[] { "foo" }, tr.ReadArguments([','], [')']));
    Assert.AreEqual(')', tr.ReadChar());
    Assert.AreEqual("bar", tr.ReadRemainder());
    Assert.IsFalse(tr.Matches('x'));
  }

  [Test]
  public void TestUtf8StreamChunkBoundariesMultiBytePositionAndBackwardSeek() {
    // Place multi-byte UTF-8 chars, CRLF, and a multi-char token across the 8192 boundary.
    var prefix = new string('a', 8190);
    var text = $"{prefix}\r\n\u4f60\u597d\tX-->tail\n123";
    var bytes = Encoding.UTF8.GetBytes(text);

    using var ms = new MemoryStream(bytes, writable: false);
    using var tr = new SchemaTextReader(ms);

    Assert.AreEqual(prefix, tr.ReadUpToAndPastTerminator("\r\n"));
    Assert.AreEqual(1, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);
    Assert.AreEqual(8192, tr.Position); // "\r\n" consumed across 8190..8192

    var cjkStartPos = tr.Position;
    Assert.AreEqual('\u4f60', tr.ReadChar()); // 3 UTF-8 bytes -> 8195
    Assert.AreEqual(cjkStartPos + 3, tr.Position);
    Assert.AreEqual('\u597d', tr.ReadChar()); // 3 UTF-8 bytes -> 8198
    Assert.AreEqual(cjkStartPos + 6, tr.Position);
    Assert.AreEqual('\t', tr.ReadChar());
    Assert.AreEqual(4, tr.IndexInLine);

    Assert.AreEqual("X", tr.ReadUpToAndPastTerminator("-->"));
    Assert.AreEqual("tail", tr.ReadLine());
    Assert.AreEqual(2, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);
    Assert.AreEqual(123, tr.ReadInt32());

    // Backward seek to start of multi-byte scalar must recompute LineNumber & IndexInLine.
    tr.Position = cjkStartPos;
    Assert.AreEqual(1, tr.LineNumber);
    Assert.AreEqual(0, tr.IndexInLine);
    Assert.AreEqual('\u4f60', tr.ReadChar());
  }
}