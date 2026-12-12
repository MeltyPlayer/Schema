using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

using CommunityToolkit.HighPerformance;

using schema.util.asserts;
using schema.util.streams;


namespace schema.binary.io;

public interface IDelayedContentOutputStream : IEndiannessStack, IDisposable {
  long Position { get; }

  long ScopedWrite(Action scopedWrite);

  void Align(uint amount);
  void Align(uint amount, byte fillByte);
  void WriteZeros(long count);
  void Fill(long count, byte fillByte);

  void WriteByte(byte value);
  void WriteBytes(ReadOnlySpan<byte> bytes);

  void WriteBytesAndFlip(ReadOnlySpan<byte> bytes, int size);

  void WriteAndFlip<T>(T value) where T : unmanaged;
  void WriteAndFlip<T>(ReadOnlySpan<T> values) where T : unmanaged;

  WriterPatch ReserveIntegerSlot(SchemaIntegerType integerType,
                                 bool isOppositeEndianness);

  void PatchIntegerSlot(WriterPatch patch, long value);

  void CopyRangeTo(long startPosition, Span<byte> destination);

  void CompleteAndCopyTo(ISizedWritableStream stream);
  Task CompleteAndCopyToAsync(Stream stream, CancellationToken cancellationToken = default);
}

public sealed class DelayedContentOutputStream : IDelayedContentOutputStream {
  private const int INITIAL_CHUNK_SIZE_ = 4096;
  private const int MAX_POOLED_CHUNK_SIZE_ = 65536;
  private const int MAX_STACKALLOC_SIZE_ = 256;

  private readonly struct ReservedSlot(
      int chunkIndex,
      int offsetInChunk,
      SchemaIntegerType integerType,
      bool isOppositeEndianness) {
    public int ChunkIndex { get; } = chunkIndex;
    public int OffsetInChunk { get; } = offsetInChunk;
    public SchemaIntegerType IntegerType { get; } = integerType;
    public bool IsOppositeEndianness { get; } = isOppositeEndianness;
  }

  private struct ByteChunk(byte[] bytes) {
    public byte[] Bytes = bytes;
    public int Count = 0;
  }

  private readonly EndiannessStackImpl endiannessImpl_;
  private readonly List<ByteChunk> chunks_ = [];
  private readonly List<ReservedSlot> reservedSlots_ = [];

  private int nextChunkSize_ = INITIAL_CHUNK_SIZE_;
  private long totalBytesWritten_ = 0;
  private bool isCompleted_ = false;
  private bool isDisposed_ = false;

  public DelayedContentOutputStream(Endianness? endianness) {
    this.endiannessImpl_ = new EndiannessStackImpl(endianness);
  }

  public long Position => this.totalBytesWritten_;

  public Endianness Endianness => this.endiannessImpl_.Endianness;

  public bool IsOppositeEndiannessOfSystem
    => this.endiannessImpl_.IsOppositeEndiannessOfSystem;

  public void PushContainerEndianness(Endianness endianness)
    => this.endiannessImpl_.PushContainerEndianness(endianness);

  public void PushMemberEndianness(Endianness endianness)
    => this.endiannessImpl_.PushMemberEndianness(endianness);

  public void PopEndianness() => this.endiannessImpl_.PopEndianness();

  internal (EndiannessSource Source, Endianness Endianness)?
      PeekEndiannessFrame() => this.endiannessImpl_.PeekFrame();

  internal void PushEndiannessFrame(
      (EndiannessSource Source, Endianness Endianness)? frame)
    => this.endiannessImpl_.PushFrame(frame);

  public long ScopedWrite(Action scopedWrite) {
    this.AssertNotCompleted_();
    var start = this.totalBytesWritten_;
    scopedWrite();
    return this.totalBytesWritten_ - start;
  }

  public void Align(uint amount) => this.Align(amount, 0);

  public void Align(uint amount, byte fillByte) {
    this.AssertNotCompleted_();
    if (amount == 0) {
      throw new ArgumentOutOfRangeException(nameof(amount));
    }

    if (amount == 1) {
      return;
    }

    var delta = GetAlign_(this.totalBytesWritten_, amount);
    this.Fill(delta, fillByte);
  }

  public void WriteZeros(long count) => this.Fill(count, 0);

  public void Fill(long count, byte fillByte) {
    this.AssertNotCompleted_();
    if (count <= 0) {
      return;
    }

    var remaining = count;
    while (remaining > 0) {
      var chunkIndex = this.EnsureWriteChunk_((int) Math.Min(remaining, this.nextChunkSize_));
      var chunk = this.chunks_[chunkIndex];
      var available = chunk.Bytes.Length - chunk.Count;
      var toFill = (int) Math.Min(remaining, available);
      chunk.Bytes.AsSpan(chunk.Count, toFill).Fill(fillByte);
      chunk.Count += toFill;
      this.chunks_[chunkIndex] = chunk;
      this.totalBytesWritten_ += toFill;
      remaining -= toFill;
    }
  }

  public void WriteByte(byte value) {
    this.AssertNotCompleted_();
    var chunkIndex = this.EnsureWriteChunk_(1);
    var chunk = this.chunks_[chunkIndex];
    chunk.Bytes[chunk.Count++] = value;
    this.chunks_[chunkIndex] = chunk;
    this.totalBytesWritten_++;
  }

  public void WriteBytes(ReadOnlySpan<byte> bytes) {
    this.AssertNotCompleted_();
    if (bytes.IsEmpty) {
      return;
    }

    var offset = 0;
    while (offset < bytes.Length) {
      var remaining = bytes.Length - offset;
      var chunkIndex = this.EnsureWriteChunk_(remaining);
      var chunk = this.chunks_[chunkIndex];
      var available = chunk.Bytes.Length - chunk.Count;
      var toCopy = Math.Min(remaining, available);
      bytes.Slice(offset, toCopy).CopyTo(chunk.Bytes.AsSpan(chunk.Count, toCopy));
      chunk.Count += toCopy;
      this.chunks_[chunkIndex] = chunk;
      this.totalBytesWritten_ += toCopy;
      offset += toCopy;
    }
  }

  public void WriteBytesAndFlip(ReadOnlySpan<byte> values, int size) {
    if (size <= 0) {
      throw new ArgumentOutOfRangeException(nameof(size));
    }

    if (values.IsEmpty) {
      return;
    }

    if (size == 1 || !this.IsOppositeEndiannessOfSystem) {
      this.WriteBytes(values);
      return;
    }

    if (values.Length % size != 0) {
      throw new ArgumentException(
          $"Byte length ({values.Length}) must be evenly divisible by element size ({size}).",
          nameof(values));
    }

    var chunkByteLimit = Math.Max(size, (MAX_STACKALLOC_SIZE_ / size) * size);
    var copyBufferLen = Math.Min(values.Length, chunkByteLimit);
    byte[]? rented = null;
    Span<byte> chunk = copyBufferLen <= MAX_STACKALLOC_SIZE_
        ? stackalloc byte[copyBufferLen]
        : (rented = ArrayPool<byte>.Shared.Rent(copyBufferLen)).AsSpan(
            0,
            copyBufferLen);
    try {
      var offset = 0;
      while (offset < values.Length) {
        var bytesToProcess = Math.Min(chunk.Length, values.Length - offset);
        bytesToProcess = (bytesToProcess / size) * size;
        var target = chunk.Slice(0, bytesToProcess);
        values.Slice(offset, bytesToProcess).CopyTo(target);
        for (var i = 0; i < bytesToProcess; i += size) {
          target.Slice(i, size).Reverse();
        }
        this.WriteBytes(target);
        offset += bytesToProcess;
      }
    } finally {
      if (rented != null) {
        ArrayPool<byte>.Shared.Return(rented);
      }
    }
  }

  public unsafe void WriteAndFlip<T>(T value) where T : unmanaged {
    T* ptr = &value;
    var span = new Span<T>(ptr, 1);
    this.WriteAndFlip<T>(span);
  }

  public unsafe void WriteAndFlip<T>(ReadOnlySpan<T> values)
      where T : unmanaged
    => this.WriteBytesAndFlip(values.AsBytes(), sizeof(T));

  public WriterPatch ReserveIntegerSlot(
      SchemaIntegerType integerType,
      bool isOppositeEndianness) {
    this.AssertNotCompleted_();
    var byteCount = GetIntegerByteCount_(integerType);
    var chunkIndex = this.EnsureContiguousChunkSpace_(byteCount);
    var chunk = this.chunks_[chunkIndex];
    var offsetInChunk = chunk.Count;
    chunk.Bytes.AsSpan(offsetInChunk, byteCount).Clear();
    chunk.Count += byteCount;
    this.chunks_[chunkIndex] = chunk;
    this.totalBytesWritten_ += byteCount;

    var slotId = this.reservedSlots_.Count;
    this.reservedSlots_.Add(
        new ReservedSlot(
            chunkIndex,
            offsetInChunk,
            integerType,
            isOppositeEndianness));
    return new WriterPatch(slotId);
  }

  public void PatchIntegerSlot(WriterPatch patch, long value) {
    this.AssertNotCompleted_();
    Asserts.True(
        patch.Id >= 0 && patch.Id < this.reservedSlots_.Count,
        "Invalid writer patch handle.");
    var slot = this.reservedSlots_[patch.Id];
    var byteCount = GetIntegerByteCount_(slot.IntegerType);
    var span = this.chunks_[slot.ChunkIndex]
                   .Bytes.AsSpan(slot.OffsetInChunk, byteCount);
    WriteIntegerToSpan_(span, slot.IntegerType, slot.IsOppositeEndianness, value);
  }

  public void CopyRangeTo(long startPosition, Span<byte> destination) {
    this.AssertNotCompleted_();
    if (startPosition < 0 || startPosition + destination.Length > this.totalBytesWritten_) {
      throw new ArgumentOutOfRangeException(nameof(startPosition));
    }

    if (destination.IsEmpty) {
      return;
    }

    var dstOffset = 0;
    var remaining = destination.Length;
    var chunkStart = 0L;
    foreach (var chunk in this.chunks_) {
      if (chunk.Count == 0) {
        continue;
      }

      var chunkEnd = chunkStart + chunk.Count;
      if (chunkEnd > startPosition && chunkStart < startPosition + destination.Length) {
        var sliceStart = (int) Math.Max(0, startPosition - chunkStart);
        var available = chunk.Count - sliceStart;
        var toCopy = Math.Min(remaining, available);
        chunk.Bytes.AsSpan(sliceStart, toCopy)
             .CopyTo(destination.Slice(dstOffset, toCopy));
        dstOffset += toCopy;
        remaining -= toCopy;
        if (remaining == 0) {
          break;
        }
      }

      chunkStart = chunkEnd;
    }
  }

  public void CompleteAndCopyTo(ISizedWritableStream stream) {
    this.AssertNotCompleted_();
    this.isCompleted_ = true;

    try {
      foreach (var chunk in this.chunks_) {
        if (chunk.Count > 0) {
          stream.Write(chunk.Bytes.AsSpan(0, chunk.Count));
        }
      }
    } finally {
      this.ReturnPooledChunks_();
    }
  }

  public async Task CompleteAndCopyToAsync(
      Stream stream,
      CancellationToken cancellationToken = default) {
    this.AssertNotCompleted_();
    this.isCompleted_ = true;

    try {
      foreach (var chunk in this.chunks_) {
        if (chunk.Count > 0) {
#if NETSTANDARD2_0
          await stream.WriteAsync(chunk.Bytes, 0, chunk.Count, cancellationToken)
                      .ConfigureAwait(false);
#else
          await stream.WriteAsync(
                          chunk.Bytes.AsMemory(0, chunk.Count),
                          cancellationToken)
                      .ConfigureAwait(false);
#endif
        }
      }
    } finally {
      this.ReturnPooledChunks_();
    }
  }

  public void Dispose() {
    if (this.isDisposed_) {
      return;
    }

    this.isDisposed_ = true;
    this.isCompleted_ = true;
    this.ReturnPooledChunks_();
  }

  private void AssertNotCompleted_()
    => Asserts.False(this.isCompleted_ || this.isDisposed_);

  private int EnsureWriteChunk_(int minRequired) {
    if (this.chunks_.Count > 0) {
      var lastIndex = this.chunks_.Count - 1;
      var last = this.chunks_[lastIndex];
      if (last.Count < last.Bytes.Length) {
        return lastIndex;
      }
    }

    return this.AllocateChunk_(minRequired);
  }

  private int EnsureContiguousChunkSpace_(int requiredBytes) {
    if (this.chunks_.Count > 0) {
      var lastIndex = this.chunks_.Count - 1;
      var last = this.chunks_[lastIndex];
      if (last.Bytes.Length - last.Count >= requiredBytes) {
        return lastIndex;
      }
    }

    return this.AllocateChunk_(requiredBytes);
  }

  private int AllocateChunk_(int minRequired) {
    var requested = Math.Max(this.nextChunkSize_, minRequired);
    var buffer = ArrayPool<byte>.Shared.Rent(requested);
    this.chunks_.Add(new ByteChunk(buffer));

    if (this.nextChunkSize_ < MAX_POOLED_CHUNK_SIZE_) {
      this.nextChunkSize_ = Math.Min(
          this.nextChunkSize_ * 2,
          MAX_POOLED_CHUNK_SIZE_);
    }

    return this.chunks_.Count - 1;
  }

  private void ReturnPooledChunks_() {
    for (var i = 0; i < this.chunks_.Count; ++i) {
      ArrayPool<byte>.Shared.Return(this.chunks_[i].Bytes);
    }

    this.chunks_.Clear();
  }

  private static long GetAlign_(long pos, long amt) {
    var delta = pos % amt;
    return delta == 0 ? 0 : amt - delta;
  }

  private static int GetIntegerByteCount_(SchemaIntegerType integerType)
    => integerType switch {
        SchemaIntegerType.Byte or SchemaIntegerType.SByte => 1,
        SchemaIntegerType.Int16 or SchemaIntegerType.UInt16 => 2,
        SchemaIntegerType.Int24 or SchemaIntegerType.UInt24 => 3,
        SchemaIntegerType.Int32 or SchemaIntegerType.UInt32 => 4,
        SchemaIntegerType.Int64 or SchemaIntegerType.UInt64 => 8,
        _ => throw new ArgumentOutOfRangeException(nameof(integerType), integerType, null),
    };

  private static void WriteIntegerToSpan_(
      Span<byte> dst,
      SchemaIntegerType integerType,
      bool isOppositeEndianness,
      long value) {
    switch (integerType) {
      case SchemaIntegerType.Byte: {
        if (value is < 0 or > byte.MaxValue) {
          throw new OverflowException($"Value {value} does not fit in Byte.");
        }
        dst[0] = (byte) value;
        return;
      }
      case SchemaIntegerType.SByte: {
        if (value is < sbyte.MinValue or > sbyte.MaxValue) {
          throw new OverflowException($"Value {value} does not fit in SByte.");
        }
        dst[0] = unchecked((byte) (sbyte) value);
        return;
      }
      case SchemaIntegerType.Int16: {
        if (value is < short.MinValue or > short.MaxValue) {
          throw new OverflowException($"Value {value} does not fit in Int16.");
        }
        if (BitConverter.IsLittleEndian) {
          BinaryPrimitives.WriteInt16LittleEndian(dst, (short) value);
        } else {
          BinaryPrimitives.WriteInt16BigEndian(dst, (short) value);
        }
        break;
      }
      case SchemaIntegerType.UInt16: {
        if (value is < 0 or > ushort.MaxValue) {
          throw new OverflowException($"Value {value} does not fit in UInt16.");
        }
        if (BitConverter.IsLittleEndian) {
          BinaryPrimitives.WriteUInt16LittleEndian(dst, (ushort) value);
        } else {
          BinaryPrimitives.WriteUInt16BigEndian(dst, (ushort) value);
        }
        break;
      }
      case SchemaIntegerType.Int24: {
        if (value is < -0x800000 or > 0x7FFFFF) {
          throw new OverflowException($"Value {value} does not fit in Int24.");
        }
        var raw = unchecked((uint) value);
        if (BitConverter.IsLittleEndian) {
          dst[0] = (byte) raw;
          dst[1] = (byte) (raw >> 8);
          dst[2] = (byte) (raw >> 16);
        } else {
          dst[0] = (byte) (raw >> 16);
          dst[1] = (byte) (raw >> 8);
          dst[2] = (byte) raw;
        }
        break;
      }
      case SchemaIntegerType.UInt24: {
        if (value is < 0 or > 0xFFFFFF) {
          throw new OverflowException($"Value {value} does not fit in UInt24.");
        }
        var raw = unchecked((uint) value);
        if (BitConverter.IsLittleEndian) {
          dst[0] = (byte) raw;
          dst[1] = (byte) (raw >> 8);
          dst[2] = (byte) (raw >> 16);
        } else {
          dst[0] = (byte) (raw >> 16);
          dst[1] = (byte) (raw >> 8);
          dst[2] = (byte) raw;
        }
        break;
      }
      case SchemaIntegerType.Int32: {
        if (value is < int.MinValue or > int.MaxValue) {
          throw new OverflowException($"Value {value} does not fit in Int32.");
        }
        if (BitConverter.IsLittleEndian) {
          BinaryPrimitives.WriteInt32LittleEndian(dst, (int) value);
        } else {
          BinaryPrimitives.WriteInt32BigEndian(dst, (int) value);
        }
        break;
      }
      case SchemaIntegerType.UInt32: {
        if (value is < 0 or > uint.MaxValue) {
          throw new OverflowException($"Value {value} does not fit in UInt32.");
        }
        if (BitConverter.IsLittleEndian) {
          BinaryPrimitives.WriteUInt32LittleEndian(dst, (uint) value);
        } else {
          BinaryPrimitives.WriteUInt32BigEndian(dst, (uint) value);
        }
        break;
      }
      case SchemaIntegerType.Int64: {
        if (BitConverter.IsLittleEndian) {
          BinaryPrimitives.WriteInt64LittleEndian(dst, value);
        } else {
          BinaryPrimitives.WriteInt64BigEndian(dst, value);
        }
        break;
      }
      case SchemaIntegerType.UInt64: {
        if (value < 0) {
          throw new OverflowException($"Value {value} does not fit in UInt64.");
        }
        if (BitConverter.IsLittleEndian) {
          BinaryPrimitives.WriteUInt64LittleEndian(dst, unchecked((ulong) value));
        } else {
          BinaryPrimitives.WriteUInt64BigEndian(dst, unchecked((ulong) value));
        }
        break;
      }
      default:
        throw new ArgumentOutOfRangeException(nameof(integerType), integerType, null);
    }

    if (isOppositeEndianness) {
      dst.Reverse();
    }
  }
}