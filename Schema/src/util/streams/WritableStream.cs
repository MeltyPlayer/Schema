using System;
using System.IO;
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;


namespace schema.util.streams;

public class WritableStream : ISeekableWritableStream {
  private readonly Stream impl_;
  private readonly bool leaveOpen_;

  public static implicit operator WritableStream(Stream impl) => new(impl);

  public WritableStream(Stream impl, bool leaveOpen = false) {
    if (impl == null) {
      throw new ArgumentNullException(nameof(impl));
    }

    if (!impl.CanWrite) {
      throw new ArgumentException("Stream must be writable.", nameof(impl));
    }

    if (!impl.CanSeek) {
      throw new ArgumentException("Stream must be seekable.", nameof(impl));
    }

    this.impl_ = impl;
    this.leaveOpen_ = leaveOpen;
  }

  internal Stream Impl => this.impl_;

  public void Dispose() {
    if (!this.leaveOpen_) {
      this.impl_.Dispose();
    }
  }

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Position;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => this.impl_.Position = value;
  }

  public long Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Length;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteByte(byte b) => this.impl_.WriteByte(b);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Write(ReadOnlySpan<byte> src) => this.impl_.Write(src);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Write(IReadableStream readableStream)
    => readableStream.CopyTo(this.impl_);
}