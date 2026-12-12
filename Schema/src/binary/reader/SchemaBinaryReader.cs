using System;
using System.IO;
using System.Runtime.CompilerServices;

using schema.util.asserts;
using schema.util.streams;


namespace schema.binary;

public sealed partial class SchemaBinaryReader : IBinaryReader {
  private bool disposed_;

  private readonly EndianBinaryBufferedStream bufferedStream_;
  private readonly ReadContext context_ = new();
  private StreamPositionManager positionManagerImpl_;

  private ISeekableReadableStream BaseStream_ {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.bufferedStream_.BaseStream;
  }

  public SchemaBinaryReader(byte[] data)
      : this(new ReadableMemoryStream(
                 data ?? throw new ArgumentNullException(nameof(data))),
             null) { }

  public SchemaBinaryReader(byte[] data, Endianness endianness)
      : this(new ReadableMemoryStream(
                 data ?? throw new ArgumentNullException(nameof(data))),
             endianness) { }

  public SchemaBinaryReader(ReadOnlyMemory<byte> data)
      : this(new ReadableMemoryStream(data), null) { }

  public SchemaBinaryReader(ReadOnlyMemory<byte> data, Endianness endianness)
      : this(new ReadableMemoryStream(data), endianness) { }

  public SchemaBinaryReader(Stream baseStream)
      : this(new ReadableStream(baseStream), null) { }

  public SchemaBinaryReader(Stream baseStream, bool leaveOpen)
      : this(new ReadableStream(baseStream, leaveOpen), null) { }

  public SchemaBinaryReader(Stream baseStream, Endianness endianness)
      : this(new ReadableStream(baseStream), endianness) { }

  public SchemaBinaryReader(Stream baseStream,
                            Endianness endianness,
                            bool leaveOpen)
      : this(new ReadableStream(baseStream, leaveOpen), endianness) { }

  public SchemaBinaryReader(ISeekableReadableStream baseStream)
      : this(baseStream, null) { }

  public SchemaBinaryReader(ISeekableReadableStream baseStream,
                            Endianness endianness)
      : this(baseStream, (Endianness?) endianness) { }

  private SchemaBinaryReader(ISeekableReadableStream baseStream,
                             Endianness? endianness) {
    if (baseStream == null) {
      throw new ArgumentNullException(nameof(baseStream));
    }

    this.bufferedStream_ = new EndianBinaryBufferedStream(endianness) {
        BaseStream = baseStream,
    };
    this.positionManagerImpl_ = new StreamPositionManager(baseStream);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Close() => Dispose();

  public void Dispose() {
    if (this.disposed_) {
      return;
    }

    this.BaseStream_?.Dispose();
    this.disposed_ = true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal void AssertCanReadElements_(long count, int bytesPerElement)
    => AssertCanReadElements_(this, count, bytesPerElement);

  internal static void AssertCanReadElements_(
      IBinaryReader br,
      long count,
      int bytesPerElement) {
    if (count < 0) {
      throw new ArgumentOutOfRangeException(
          nameof(count),
          "Element count cannot be negative.");
    }

    if (count == 0 || bytesPerElement <= 0) {
      return;
    }

    var remaining = br.Length - br.Position;
    var safeRemaining = Math.Max(0, remaining);
    if (count > safeRemaining / bytesPerElement) {
      Asserts.True(
          false,
          $"Attempted to read {count} element(s) of {bytesPerElement} byte(s) at position {br.Position}, but only {safeRemaining} byte(s) remain in current scope (length {br.Length}).");
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void AssertCanReadBytes_(long byteCount) {
    if (byteCount <= 0) {
      return;
    }

    var remaining = this.Length - this.Position;
    if (byteCount > remaining) {
      Asserts.True(
          false,
          $"Attempted to read {byteCount} byte(s) at position {this.Position}, but only {Math.Max(0, remaining)} byte(s) remain in current scope (length {this.Length}).");
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void FillBuffer(Span<byte> data, int stride) {
    this.AssertCanReadBytes_(data.Length);
    this.bufferedStream_.FillBuffer(data, stride);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void FillBuffer_(long count, int? optStride = null) {
    this.AssertCanReadBytes_(count);
    this.bufferedStream_.FillBuffer(count, optStride);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadIntoBuffer(Span<byte> dst) {
    this.AssertCanReadBytes_(dst.Length);
    this.BaseStream_.ReadIntoBuffer(dst);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int TryToReadIntoBuffer(Span<byte> dst) {
    var position = this.Position;
    var length = this.Length;

    var remaining = length - position;
    if (remaining <= 0 || dst.Length == 0) {
      return 0;
    }

    var maxReadCount = (int) Math.Min(dst.Length, remaining);
    var target = dst.Slice(0, maxReadCount);

    var totalRead = 0;
    while (totalRead < maxReadCount) {
      var actualReadCount =
          this.BaseStream_.TryToReadIntoBuffer(target.Slice(totalRead));
      if (actualReadCount == 0) {
        break;
      }
      totalRead += actualReadCount;
    }

    return totalRead;
  }
}