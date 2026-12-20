using System;
using System.IO;
using System.Text;

using NUnit.Framework;

using schema.util.asserts;


namespace schema.text.reader;

internal sealed class SchemaTextReaderCoverageTests {
  private sealed class PairRecord : ITextDeserializable {
    public string Key { get; private set; } = "";
    public int Value { get; private set; }

    public void Read(ITextReader tr) {
      tr.SkipWhitespace();
      this.Key = tr.ReadWord();
      tr.AssertChar(':');
      this.Value = tr.ReadInt32();
      tr.AssertChar(';');
    }
  }

  [Test]
  public void TestPeekCharTryPeekTryReadSkipAndReset() {
    using var tr = new SchemaTextReader("  aaabXY");
    Assert.AreEqual(' ', tr.PeekChar());
    Assert.IsTrue(tr.TryPeekChar(out var p0) && p0 == ' ');
    Assert.AreEqual(0, tr.Position);

    tr.SkipWhitespace();
    Assert.AreEqual('a', tr.PeekChar());

    tr.SkipManyIfPresent('a');
    tr.SkipOnceIfPresent('b');
    tr.SkipOnceIfPresent('z'); // absent: no-op

    Assert.IsTrue(tr.TryReadChar(out var c1) && c1 == 'X');
    Assert.IsTrue(tr.TryReadChar(out var c2) && c2 == 'Y');
    Assert.IsFalse(tr.TryReadChar(out _));
    Assert.IsFalse(tr.TryPeekChar(out _));
    Assert.Throws<Asserts.AssertionException>(() => _ = tr.PeekChar());

    tr.Reset("hello,world!");
    Span<char> smallBuf = stackalloc char[3];
    Assert.IsFalse(tr.TryReadUpToStartOfTerminator([','], smallBuf, out _));
    Assert.AreEqual(0, tr.Position);

    Span<char> fitBuf = stackalloc char[10];
    Assert.IsTrue(tr.TryReadUpToStartOfTerminator([','], fitBuf, out var written));
    Assert.AreEqual("hello", fitBuf.Slice(0, written).ToString());
    tr.AssertChar(',');

    var past = tr.ReadUpToAndPastTerminatorSpan('!', fitBuf);
    Assert.AreEqual("world", past.ToString());
    Assert.IsTrue(tr.Eof);

    using var stream = new MemoryStream(Encoding.UTF8.GetBytes("reset_stream"));
    tr.Reset(stream);
    Assert.AreEqual("reset_stream", tr.ReadRemainder());
  }

  [Test]
  public void TestReadNewTryReadNewAndReadNews() {
    using var tr = new SchemaTextReader("first:10; second:20; third:30;");

    var first = tr.ReadNew<PairRecord>();
    Assert.AreEqual("first", first.Key);
    Assert.AreEqual(10, first.Value);

    tr.ReadNews<PairRecord>(out var outPairs, 2);
    Assert.AreEqual(2, outPairs.Length);
    Assert.AreEqual("second", outPairs[0].Key);
    Assert.AreEqual(20, outPairs[0].Value);
    Assert.AreEqual("third", outPairs[1].Key);
    Assert.AreEqual(30, outPairs[1].Value);

    tr.Position = 0;
    var pairs = tr.ReadNews<PairRecord>(3);
    Assert.AreEqual(3, pairs.Length);

    using var mixed = new SchemaTextReader("bad_token  ok:99;");
    Assert.IsFalse(mixed.TryReadNew<PairRecord>(out var failed));
    Assert.IsNull(failed);
    Assert.AreEqual(0, mixed.Position);

    Assert.AreEqual("bad_token", mixed.ReadWord());
    Assert.IsTrue(mixed.TryReadNew<PairRecord>(out var succeeded));
    Assert.IsNotNull(succeeded);
    Assert.AreEqual("ok", succeeded!.Key);
    Assert.AreEqual(99, succeeded.Value);
  }
}

