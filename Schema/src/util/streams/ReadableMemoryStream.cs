using System;
using System.IO;
using System.Runtime.CompilerServices;


namespace schema.util.streams;

internal sealed class ReadableMemoryStream(ReadOnlyMemory<byte> memory)
    : ISeekableReadableStream {
  private readonly ReadOnlyMemory<byte> memory_ = memory;
  private long position_;

  public void Dispose() { }

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.position_;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set {
      if (value < 0) {
        throw new ArgumentOutOfRangeException(nameof(value));
      }

      this.position_ = value;
    }
  }

  public long Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.memory_.Length;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public byte ReadByte() {
    if (this.position_ >= this.memory_.Length) {
      throw new EndOfStreamException();
    }

    return this.memory_.Span[(int) this.position_++];
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadIntoBuffer(Span<byte> dst) {
    if (dst.Length == 0) {
      return;
    }

    if (this.memory_.Length - this.position_ < dst.Length) {
      throw new EndOfStreamException();
    }

    this.memory_.Span.Slice((int) this.position_, dst.Length).CopyTo(dst);
    this.position_ += dst.Length;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int TryToReadIntoBuffer(Span<byte> dst) {
    var available = this.memory_.Length - this.position_;
    if (available <= 0 || dst.Length == 0) {
      return 0;
    }

    var toCopy = (int) Math.Min(available, dst.Length);
    this.memory_.Span.Slice((int) this.position_, toCopy).CopyTo(dst);
    this.position_ += toCopy;
    return toCopy;
  }
}
