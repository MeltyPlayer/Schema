using System;
using System.IO;
using System.Text;

using NUnit.Framework;


namespace schema.util.streams;

public class UnbufferedStreamReaderTests {
  [Test]
  public void TestConstructorGuards() {
    Assert.Throws<ArgumentNullException>(() => _ = new UnbufferedStreamReader(null!, null));
    using var nonSeekable = new ChunkedStream([1, 2, 3], canSeek: false);
    Assert.Throws<ArgumentException>(() => _ = new UnbufferedStreamReader(nonSeekable, null));
  }

  [Test]
  public void TestBomDetectionAcrossShortReads() {
    var payload = "hello"u8.ToArray();
    var withBom = new byte[3 + payload.Length];
    withBom[0] = 0xEF;
    withBom[1] = 0xBB;
    withBom[2] = 0xBF;
    payload.CopyTo(withBom, 3);

    using var chunked = new ChunkedStream(withBom, maxReadBytesPerCall: 1);
    using var reader = new UnbufferedStreamReader(chunked, Encoding.Latin1);
    Assert.AreEqual(Encoding.UTF8.CodePage, reader.Encoding.CodePage);

    Span<char> chars = stackalloc char[5];
    var read = reader.ReadChars(chars);
    Assert.AreEqual(5, read);
    Assert.AreEqual("hello", new string(chars));
    Assert.IsTrue(reader.Eof);
  }

  [Test]
  public void TestPendingSurrogateLowDrainedAtEofAndLargeDst() {
    const string text = "A\U0001F600";
    var utf8 = Encoding.UTF8.GetBytes(text);

    using var chunked = new ChunkedStream(utf8, maxReadBytesPerCall: 1);
    using var reader = new UnbufferedStreamReader(chunked, new UTF8Encoding(false));

    Span<char> single = stackalloc char[1];
    Assert.AreEqual(1, reader.ReadChars(single));
    Assert.AreEqual('A', single[0]);

    // Reads high surrogate; low surrogate remains pending at physical EOF
    Assert.AreEqual(1, reader.ReadChars(single));
    Assert.IsTrue(char.IsHighSurrogate(single[0]));
    Assert.IsFalse(reader.Eof);
    Assert.GreaterOrEqual(reader.MaxRemainingChars, 1);

    // Must still drain pending low surrogate via ReadChars even when underlying stream is at EOF
    Assert.AreEqual(1, reader.ReadChars(single));
    Assert.IsTrue(char.IsLowSurrogate(single[0]));
    Assert.IsTrue(reader.Eof);

    // Large destination length check won't overflow Encoding.GetMaxByteCount
    reader.Position = 0;
    using var mem = new MemoryStream(utf8);
    using var reader2 = new UnbufferedStreamReader(mem, new UTF8Encoding(false));
    Span<char> buf = new char[16];
    Assert.AreEqual(3, reader2.ReadChars(buf));
    Assert.AreEqual(text, new string(buf.Slice(0, 3)));
  }

  private sealed class ChunkedStream(
      byte[] data,
      int maxReadBytesPerCall = 1,
      bool canSeek = true) : Stream {
    private int position_;

    public override bool CanRead => true;
    public override bool CanSeek => canSeek;
    public override bool CanWrite => false;
    public override long Length => data.Length;
    public override long Position {
      get => canSeek ? this.position_ : throw new NotSupportedException();
      set => this.position_ = canSeek ? checked((int) value) : throw new NotSupportedException();
    }

    public override void Flush() { }

    public override int Read(byte[] buffer, int offset, int count) {
      var remaining = data.Length - this.position_;
      if (remaining <= 0) {
        return 0;
      }

      var toCopy = Math.Min(remaining, Math.Min(count, maxReadBytesPerCall));
      Array.Copy(data, this.position_, buffer, offset, toCopy);
      this.position_ += toCopy;
      return toCopy;
    }

    public override long Seek(long offset, SeekOrigin origin)
      => origin switch {
          SeekOrigin.Begin => this.Position = offset,
          SeekOrigin.Current => this.Position += offset,
          SeekOrigin.End => this.Position = this.Length + offset,
          _ => throw new ArgumentOutOfRangeException(nameof(origin)),
      };

    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
  }
}

