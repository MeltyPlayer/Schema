using System;
using System.Buffers;


namespace schema.binary;

internal sealed class PooledByteBufferWriter : IBufferWriter<byte>, IDisposable {
  private byte[] buffer_ = Array.Empty<byte>();
  private int written_;

  public PooledByteBufferWriter() { }

  public PooledByteBufferWriter(int initialCapacity) {
    if (initialCapacity > 0) {
      this.buffer_ = ArrayPool<byte>.Shared.Rent(initialCapacity);
    }
  }

  public void Reset() => this.written_ = 0;

  public byte[] Buffer => this.buffer_;
  public int WrittenCount => this.written_;
  public ReadOnlySpan<byte> WrittenSpan => new(this.buffer_, 0, this.written_);

  public void Advance(int count) {
    if (count < 0 || count > this.buffer_.Length - this.written_) {
      throw new ArgumentOutOfRangeException(nameof(count));
    }

    this.written_ += count;
  }

  public Memory<byte> GetMemory(int sizeHint = 0) {
    this.EnsureCapacity_(sizeHint);
    return this.buffer_.AsMemory(this.written_);
  }

  public Span<byte> GetSpan(int sizeHint = 0) {
    this.EnsureCapacity_(sizeHint);
    return this.buffer_.AsSpan(this.written_);
  }

  private void EnsureCapacity_(int sizeHint) {
    if (sizeHint < 0) {
      throw new ArgumentOutOfRangeException(nameof(sizeHint));
    }

    if (sizeHint == 0) {
      sizeHint = 1;
    }

    if (this.buffer_.Length - this.written_ >= sizeHint) {
      return;
    }

    var needed = checked(this.written_ + sizeHint);
    var nextSize = Math.Max(needed, Math.Max(256, this.buffer_.Length * 2));
    var next = ArrayPool<byte>.Shared.Rent(nextSize);
    if (this.written_ > 0) {
      System.Buffer.BlockCopy(this.buffer_, 0, next, 0, this.written_);
    }

    if (this.buffer_.Length > 0) {
      ArrayPool<byte>.Shared.Return(this.buffer_);
    }

    this.buffer_ = next;
  }

  public void Dispose() {
    var buf = this.buffer_;
    if (buf.Length > 0) {
      this.buffer_ = Array.Empty<byte>();
      this.written_ = 0;
      ArrayPool<byte>.Shared.Return(buf);
    }
  }
}

