using System;
using System.IO;
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;

using schema.util.asserts;


namespace schema.util.streams;

public class ReadableStream : ISeekableReadableStream {
  private readonly bool leaveOpen_;

  internal Stream Impl { get; }

  public static implicit operator ReadableStream(Stream impl) => new(impl);

  public ReadableStream(Stream impl, bool leaveOpen = false)
      : this(impl, leaveOpen, allowUnseekable: false) { }

  internal ReadableStream(Stream impl, bool leaveOpen, bool allowUnseekable) {
    if (impl == null) {
      throw new ArgumentNullException(nameof(impl));
    }

    if (!impl.CanRead || (!allowUnseekable && !impl.CanSeek)) {
      throw new ArgumentException("Stream must be readable and seekable.", nameof(impl));
    }

    this.Impl = impl;
    this.leaveOpen_ = leaveOpen;
  }

  public bool CanSeek => this.Impl.CanSeek;

  public ReadableStream(byte[] impl) : this(new MemoryStream(impl)) { }

  public void Dispose() {
    if (!this.leaveOpen_) {
      this.Impl.Dispose();
    }
  }

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.Impl.Position;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => this.Impl.Position = value;
  }

  public long Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.Impl.Length;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public byte ReadByte() {
    var value = this.Impl.ReadByte();
    if (value == -1) {
      throw new EndOfStreamException();
    }

    return (byte) value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadIntoBuffer(Span<byte> dst) {
#if NET7_0_OR_GREATER
    this.Impl.ReadExactly(dst);
#else
    var totalRead = 0;
    while (totalRead < dst.Length) {
      var bytesRead = this.Impl.Read(dst.Slice(totalRead));
      if (bytesRead == 0) {
        throw new EndOfStreamException();
      }
      totalRead += bytesRead;
    }
#endif
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int TryToReadIntoBuffer(Span<byte> dst) => this.Impl.Read(dst);
}