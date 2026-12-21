using System;
using System.IO;


namespace schema.testing;

/// <summary>
/// Read-only in-memory <see cref="Stream"/> with configurable chunk size limits and seekability for testing streaming paths.
/// </summary>
public sealed class ChunkedMemoryStream(
    byte[] data,
    int maxRead = int.MaxValue,
    bool seekable = false) : Stream {
  private readonly byte[] data_ = data ?? throw new ArgumentNullException(nameof(data));
  private readonly int maxRead_ = maxRead > 0 ? maxRead : throw new ArgumentOutOfRangeException(nameof(maxRead));
  private long pos_;

  public bool Disposed { get; private set; }

  public override bool CanRead => true;
  public override bool CanSeek => seekable;
  public override bool CanWrite => false;
  public override long Length => seekable ? this.data_.Length : throw new NotSupportedException();

  public override long Position {
    get => seekable ? this.pos_ : throw new NotSupportedException();
    set {
      if (!seekable) {
        throw new NotSupportedException();
      }
      this.pos_ = value;
    }
  }

  public override void Flush() { }

  public override int Read(byte[] buffer, int offset, int count) {
    var avail = (int) Math.Min(Math.Min(count, this.maxRead_), this.data_.Length - this.pos_);
    if (avail <= 0) {
      return 0;
    }
    Buffer.BlockCopy(this.data_, (int) this.pos_, buffer, offset, avail);
    this.pos_ += avail;
    return avail;
  }

  public override long Seek(long offset, SeekOrigin origin) {
    if (!seekable) {
      throw new NotSupportedException();
    }
    var target = origin switch {
        SeekOrigin.Begin   => offset,
        SeekOrigin.Current => this.pos_ + offset,
        SeekOrigin.End     => this.data_.Length + offset,
        _                  => throw new ArgumentOutOfRangeException(nameof(origin)),
    };
    if (target < 0) {
      throw new IOException("Attempted to seek before the beginning of the stream.");
    }
    this.pos_ = target;
    return target;
  }

  public override void SetLength(long value) => throw new NotSupportedException();
  public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

  protected override void Dispose(bool disposing) {
    this.Disposed = true;
    base.Dispose(disposing);
  }
}

