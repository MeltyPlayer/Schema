using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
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

  WriterPatch ReserveIntegerSlot(IntegerType integerType,
                                 bool isOppositeEndianness);

  void PatchIntegerSlot(WriterPatch patch, long value);

  void PatchComputedIntegerSlot(WriterPatch patch, long value);

  void CopyRangeTo(long startPosition, Span<byte> destination);

  bool TryGetRangeSpan(long startPosition, int length, out ReadOnlySpan<byte> span);

  void CompleteAndCopyTo(ISizedWritableStream stream);
  void CompleteAndCopyTo(IBufferWriter<byte> destination);
  byte[] ToArray();
  Task CompleteAndCopyToAsync(Stream stream, CancellationToken cancellationToken = default);
}

public sealed class DelayedContentOutputStream : IDelayedContentOutputStream {
  private const int INITIAL_CHUNK_SIZE_ = 4096;
  private const int MAX_POOLED_CHUNK_SIZE_ = 65536;
  private const int MAX_STACKALLOC_SIZE_ = 256;

  private readonly struct ReservedSlot(
      int chunkIndex,
      int offsetInChunk,
      IntegerType integerType,
      bool isOppositeEndianness) {
    public int ChunkIndex { get; } = chunkIndex;
    public int OffsetInChunk { get; } = offsetInChunk;
    public IntegerType IntegerType { get; } = integerType;
    public bool IsOppositeEndianness { get; } = isOppositeEndianness;
  }

  private struct ByteChunk(byte[] bytes, long startOffset) {
    public byte[] Bytes = bytes;
    public long StartOffset = startOffset;
    public int Count = 0;
  }

  private EndiannessStackCore endiannessImpl_;
  private ByteChunk firstChunk_;
  private bool hasFirstChunk_;
  private List<ByteChunk>? overflowChunks_;
  private List<ReservedSlot>? reservedSlots_;

  private byte[]? tailBytes_;
  private int tailCount_;
  private int tailLength_;

  private int nextChunkSize_ = INITIAL_CHUNK_SIZE_;
  private long totalBytesWritten_ = 0;
  private bool isOppositeEndianness_;
  private bool isCompleted_ = false;
  private bool isDisposed_ = false;

  public DelayedContentOutputStream(Endianness? endianness) {
    this.endiannessImpl_.Init(endianness);
    this.isOppositeEndianness_ = this.endiannessImpl_.IsOppositeEndiannessOfSystem;
  }

  public void Reset(Endianness? endianness) {
    this.endiannessImpl_.Reset(endianness);
    this.isOppositeEndianness_ = this.endiannessImpl_.IsOppositeEndiannessOfSystem;
    this.reservedSlots_?.Clear();
    this.totalBytesWritten_ = 0;
    this.isCompleted_ = false;
    this.isDisposed_ = false;
    if (this.overflowChunks_ is { Count: > 0 } overflow) {
      for (var i = 0; i < overflow.Count; ++i) {
        ArrayPool<byte>.Shared.Return(overflow[i].Bytes);
      }
      overflow.Clear();
    }
    if (this.hasFirstChunk_) {
      this.firstChunk_.Count = 0;
      this.firstChunk_.StartOffset = 0;
      this.tailBytes_ = this.firstChunk_.Bytes;
      this.tailCount_ = 0;
      this.tailLength_ = this.tailBytes_.Length;
      this.nextChunkSize_ = Math.Min(Math.Max(INITIAL_CHUNK_SIZE_, this.tailLength_ * 2), MAX_POOLED_CHUNK_SIZE_);
    } else {
      this.tailBytes_ = null;
      this.tailCount_ = 0;
      this.tailLength_ = 0;
      this.nextChunkSize_ = INITIAL_CHUNK_SIZE_;
    }
  }

  public long Position => this.totalBytesWritten_;

  public Endianness Endianness => this.endiannessImpl_.Endianness;

  public bool IsOppositeEndiannessOfSystem => this.isOppositeEndianness_;

  public void PushContainerEndianness(Endianness endianness) {
    this.endiannessImpl_.PushContainerEndianness(endianness);
    this.isOppositeEndianness_ = this.endiannessImpl_.IsOppositeEndiannessOfSystem;
  }

  public void PushMemberEndianness(Endianness endianness) {
    this.endiannessImpl_.PushMemberEndianness(endianness);
    this.isOppositeEndianness_ = this.endiannessImpl_.IsOppositeEndiannessOfSystem;
  }

  public void PopEndianness() {
    this.endiannessImpl_.PopEndianness();
    this.isOppositeEndianness_ = this.endiannessImpl_.IsOppositeEndiannessOfSystem;
  }

  internal (EndiannessSource Source, Endianness Endianness)?
      PeekEndiannessFrame() => this.endiannessImpl_.PeekFrame();

  internal void PushEndiannessFrame(
      (EndiannessSource Source, Endianness Endianness)? frame) {
    this.endiannessImpl_.PushFrame(frame);
    this.isOppositeEndianness_ = this.endiannessImpl_.IsOppositeEndiannessOfSystem;
  }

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
    if (delta > 0) {
      this.Fill(delta, fillByte);
    }
  }

  public void WriteZeros(long count) => this.Fill(count, 0);

  public void Fill(long count, byte fillByte) {
    if (count <= 0) {
      this.AssertNotCompleted_();
      return;
    }
    this.AssertNotCompleted_();

    var remaining = count;
    while (remaining > 0) {
      var available = this.tailLength_ - this.tailCount_;
      if (available <= 0) {
        this.AllocateChunk_((int) Math.Min(remaining, this.nextChunkSize_));
        available = this.tailLength_ - this.tailCount_;
      }

      var toFill = (int) Math.Min(remaining, available);
      this.tailBytes_!.AsSpan(this.tailCount_, toFill).Fill(fillByte);
      this.tailCount_ += toFill;
      this.totalBytesWritten_ += toFill;
      remaining -= toFill;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteByte(byte value) {
    var count = this.tailCount_;
    if (count < this.tailLength_) {
      this.tailBytes_![count] = value;
      this.tailCount_ = count + 1;
      this.totalBytesWritten_++;
      return;
    }

    this.WriteByteSlow_(value);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void WriteByteSlow_(byte value) {
    this.AssertNotCompleted_();
    this.AllocateChunk_(1);
    this.tailBytes_![this.tailCount_++] = value;
    this.totalBytesWritten_++;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal void WriteScalar2(ushort raw) {
    if (this.isOppositeEndianness_) {
      raw = BinaryPrimitives.ReverseEndianness(raw);
    }

    var count = this.tailCount_;
    if (count + 2 <= this.tailLength_) {
      Unsafe.WriteUnaligned(ref this.tailBytes_![count], raw);
      this.tailCount_ = count + 2;
      this.totalBytesWritten_ += 2;
      return;
    }

    this.WriteScalar2Slow_(raw);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private unsafe void WriteScalar2Slow_(ushort raw) {
    this.AssertNotCompleted_();
    var ptr = &raw;
    this.WriteBytesSlow_(new ReadOnlySpan<byte>(ptr, sizeof(ushort)));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal void WriteScalar4(uint raw) {
    if (this.isOppositeEndianness_) {
      raw = BinaryPrimitives.ReverseEndianness(raw);
    }

    var count = this.tailCount_;
    if (count + 4 <= this.tailLength_) {
      Unsafe.WriteUnaligned(ref this.tailBytes_![count], raw);
      this.tailCount_ = count + 4;
      this.totalBytesWritten_ += 4;
      return;
    }

    this.WriteScalar4Slow_(raw);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private unsafe void WriteScalar4Slow_(uint raw) {
    this.AssertNotCompleted_();
    var ptr = &raw;
    this.WriteBytesSlow_(new ReadOnlySpan<byte>(ptr, sizeof(uint)));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal void WriteScalar8(ulong raw) {
    if (this.isOppositeEndianness_) {
      raw = BinaryPrimitives.ReverseEndianness(raw);
    }

    var count = this.tailCount_;
    if (count + 8 <= this.tailLength_) {
      Unsafe.WriteUnaligned(ref this.tailBytes_![count], raw);
      this.tailCount_ = count + 8;
      this.totalBytesWritten_ += 8;
      return;
    }

    this.WriteScalar8Slow_(raw);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private unsafe void WriteScalar8Slow_(ulong raw) {
    this.AssertNotCompleted_();
    var ptr = &raw;
    this.WriteBytesSlow_(new ReadOnlySpan<byte>(ptr, sizeof(ulong)));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteBytes(ReadOnlySpan<byte> bytes) {
    if (bytes.IsEmpty) {
      this.AssertNotCompleted_();
      return;
    }

    var count = this.tailCount_;
    if (bytes.Length <= this.tailLength_ - count) {
      bytes.CopyTo(this.tailBytes_!.AsSpan(count, bytes.Length));
      this.tailCount_ = count + bytes.Length;
      this.totalBytesWritten_ += bytes.Length;
      return;
    }

    this.WriteBytesSlow_(bytes);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void WriteBytesSlow_(ReadOnlySpan<byte> bytes) {
    this.AssertNotCompleted_();
    var offset = 0;
    while (offset < bytes.Length) {
      var remaining = bytes.Length - offset;
      var available = this.tailLength_ - this.tailCount_;
      if (available <= 0) {
        this.AllocateChunk_(remaining);
        available = this.tailLength_ - this.tailCount_;
      }

      var toCopy = Math.Min(remaining, available);
      bytes.Slice(offset, toCopy)
           .CopyTo(this.tailBytes_!.AsSpan(this.tailCount_, toCopy));
      this.tailCount_ += toCopy;
      this.totalBytesWritten_ += toCopy;
      offset += toCopy;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteBytesAndFlip(ReadOnlySpan<byte> values, int size) {
    if (size <= 0) {
      throw new ArgumentOutOfRangeException(nameof(size));
    }

    if (values.IsEmpty) {
      this.AssertNotCompleted_();
      return;
    }

    if (size == 1 || !this.isOppositeEndianness_) {
      this.WriteBytes(values);
      return;
    }

    this.WriteBytesAndFlipUnconditional(values, size);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteBytesAndFlipUnconditional(ReadOnlySpan<byte> values, int size) {
    if (size <= 0) {
      throw new ArgumentOutOfRangeException(nameof(size));
    }

    if (values.IsEmpty) {
      this.AssertNotCompleted_();
      return;
    }

    if (size == 1) {
      this.WriteBytes(values);
      return;
    }

    this.AssertNotCompleted_();
    if (values.Length % size != 0) {
      throw new ArgumentException(
          $"Byte length ({values.Length}) must be evenly divisible by element size ({size}).",
          nameof(values));
    }

    var offset = 0;
    while (offset < values.Length) {
      var remaining = values.Length - offset;
      var available = this.tailLength_ - this.tailCount_;
      if (available <= 0) {
        this.AllocateChunk_(remaining);
        available = this.tailLength_ - this.tailCount_;
      }

      if (available < size) {
        this.WriteSingleReversedElementSlow_(values.Slice(offset, size));
        offset += size;
        continue;
      }

      var bytesToWrite = Math.Min(remaining, (available / size) * size);
      var src = values.Slice(offset, bytesToWrite);
      var dst = this.tailBytes_!.AsSpan(this.tailCount_, bytesToWrite);
      WriteReversedElements_(src, dst, size);
      this.tailCount_ += bytesToWrite;
      this.totalBytesWritten_ += bytesToWrite;
      offset += bytesToWrite;
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void WriteSingleReversedElementSlow_(ReadOnlySpan<byte> element) {
    Span<byte> scratch = element.Length <= MAX_STACKALLOC_SIZE_
        ? stackalloc byte[element.Length]
        : new byte[element.Length];
    element.CopyTo(scratch);
    scratch.Reverse();
    this.WriteBytes(scratch);
  }

  private static void WriteReversedElements_(
      ReadOnlySpan<byte> src,
      Span<byte> dst,
      int size) {
    switch (size) {
      case 2: {
#if NET8_0_OR_GREATER
        BinaryPrimitives.ReverseEndianness(
            MemoryMarshal.Cast<byte, ushort>(src),
            MemoryMarshal.Cast<byte, ushort>(dst));
#else
        ref var srcRef = ref MemoryMarshal.GetReference(src);
        ref var dstRef = ref MemoryMarshal.GetReference(dst);
        for (var i = 0; i < src.Length; i += 2) {
          var v = Unsafe.ReadUnaligned<ushort>(ref Unsafe.Add(ref srcRef, i));
          Unsafe.WriteUnaligned(
              ref Unsafe.Add(ref dstRef, i),
              BinaryPrimitives.ReverseEndianness(v));
        }
#endif
        return;
      }
      case 4: {
#if NET8_0_OR_GREATER
        BinaryPrimitives.ReverseEndianness(
            MemoryMarshal.Cast<byte, uint>(src),
            MemoryMarshal.Cast<byte, uint>(dst));
#else
        ref var srcRef = ref MemoryMarshal.GetReference(src);
        ref var dstRef = ref MemoryMarshal.GetReference(dst);
        for (var i = 0; i < src.Length; i += 4) {
          var v = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref srcRef, i));
          Unsafe.WriteUnaligned(
              ref Unsafe.Add(ref dstRef, i),
              BinaryPrimitives.ReverseEndianness(v));
        }
#endif
        return;
      }
      case 8: {
#if NET8_0_OR_GREATER
        BinaryPrimitives.ReverseEndianness(
            MemoryMarshal.Cast<byte, ulong>(src),
            MemoryMarshal.Cast<byte, ulong>(dst));
#else
        ref var srcRef = ref MemoryMarshal.GetReference(src);
        ref var dstRef = ref MemoryMarshal.GetReference(dst);
        for (var i = 0; i < src.Length; i += 8) {
          var v = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref srcRef, i));
          Unsafe.WriteUnaligned(
              ref Unsafe.Add(ref dstRef, i),
              BinaryPrimitives.ReverseEndianness(v));
        }
#endif
        return;
      }
      default: {
        src.CopyTo(dst);
        for (var i = 0; i < dst.Length; i += size) {
          dst.Slice(i, size).Reverse();
        }
        return;
      }
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public unsafe void WriteAndFlip<T>(T value) where T : unmanaged {
    T* ptr = &value;
    var span = new Span<T>(ptr, 1);
    this.WriteAndFlip<T>(span);
  }

#if NET8_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetWriteSpan(int byteCount, out Span<byte> span) {
    if (this.isCompleted_ ||
        (uint) byteCount > (uint) (this.tailLength_ - this.tailCount_)) {
      span = default;
      return false;
    }

    span = this.tailBytes_!.AsSpan(this.tailCount_, byteCount);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AdvanceWriteSpan(int byteCount) {
    this.tailCount_ += byteCount;
    this.totalBytesWritten_ += byteCount;
  }

  internal IBufferWriter<byte> AsBufferWriter() => new TailBufferWriter_(this);

  private sealed class TailBufferWriter_(DelayedContentOutputStream owner)
      : IBufferWriter<byte> {
    public void Advance(int count) {
      owner.AssertNotCompleted_();
      if (count < 0 || count > owner.tailLength_ - owner.tailCount_) {
        throw new ArgumentOutOfRangeException(nameof(count));
      }
      owner.tailCount_ += count;
      owner.totalBytesWritten_ += count;
    }

    public Memory<byte> GetMemory(int sizeHint = 0) {
      owner.AssertNotCompleted_();
      if (sizeHint < 0) {
        throw new ArgumentOutOfRangeException(nameof(sizeHint));
      }
      var needed = Math.Max(1, sizeHint);
      if (owner.tailLength_ - owner.tailCount_ < needed) {
        owner.AllocateChunk_(needed);
      }
      return owner.tailBytes_!.AsMemory(owner.tailCount_);
    }

    public Span<byte> GetSpan(int sizeHint = 0) {
      owner.AssertNotCompleted_();
      if (sizeHint < 0) {
        throw new ArgumentOutOfRangeException(nameof(sizeHint));
      }
      var needed = Math.Max(1, sizeHint);
      if (owner.tailLength_ - owner.tailCount_ < needed) {
        owner.AllocateChunk_(needed);
      }
      return owner.tailBytes_!.AsSpan(owner.tailCount_);
    }
  }
#endif

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public unsafe void WriteAndFlip<T>(ReadOnlySpan<T> values)
      where T : unmanaged
    => this.WriteBytesAndFlip(values.AsBytes(), sizeof(T));

  public WriterPatch ReserveIntegerSlot(
      IntegerType integerType,
      bool isOppositeEndianness) {
    this.AssertNotCompleted_();
    var byteCount = GetIntegerByteCount_(integerType);
    if (this.tailLength_ - this.tailCount_ < byteCount) {
      this.AllocateChunk_(byteCount);
    }

    var chunkIndex = this.overflowChunks_?.Count ?? 0;
    var offsetInChunk = this.tailCount_;
    this.tailBytes_!.AsSpan(offsetInChunk, byteCount).Clear();
    this.tailCount_ = offsetInChunk + byteCount;
    this.totalBytesWritten_ += byteCount;

    var reservedSlots = this.reservedSlots_ ??= [];
    var slotId = reservedSlots.Count;
    reservedSlots.Add(
        new ReservedSlot(
            chunkIndex,
            offsetInChunk,
            integerType,
            isOppositeEndianness));
    return new WriterPatch(slotId);
  }

  public void PatchIntegerSlot(WriterPatch patch, long value)
    => this.PatchIntegerSlotImpl_(patch, value, allowNegativeUInt64Bits: false);

  public void PatchComputedIntegerSlot(WriterPatch patch, long value)
    => this.PatchIntegerSlotImpl_(patch, value, allowNegativeUInt64Bits: true);

  private void PatchIntegerSlotImpl_(
      WriterPatch patch,
      long value,
      bool allowNegativeUInt64Bits) {
    this.AssertNotCompleted_();
    var reservedSlots = this.reservedSlots_;
    Asserts.True(
        reservedSlots != null && patch.Id >= 0 && patch.Id < reservedSlots.Count,
        "Invalid writer patch handle.");
    var slot = reservedSlots![patch.Id];
    var byteCount = GetIntegerByteCount_(slot.IntegerType);
    var chunkBytes = slot.ChunkIndex == 0
        ? this.firstChunk_.Bytes
        : this.overflowChunks_![slot.ChunkIndex - 1].Bytes;
    var span = chunkBytes.AsSpan(slot.OffsetInChunk, byteCount);
    WriteIntegerToSpan_(
        span,
        slot.IntegerType,
        slot.IsOppositeEndianness,
        value,
        allowNegativeUInt64Bits);
  }

  public bool TryGetRangeSpan(
      long startPosition,
      int length,
      out ReadOnlySpan<byte> span) {
    this.AssertNotCompleted_();
    if (length < 0) {
      throw new ArgumentOutOfRangeException(nameof(length));
    }

    if (startPosition < 0 || startPosition > this.totalBytesWritten_ - length) {
      throw new ArgumentOutOfRangeException(nameof(startPosition));
    }

    if (length == 0) {
      span = ReadOnlySpan<byte>.Empty;
      return true;
    }

    this.FlushTailChunk_();

    if (this.hasFirstChunk_ && startPosition < this.firstChunk_.Count) {
      if (startPosition + length <= this.firstChunk_.Count) {
        span = new ReadOnlySpan<byte>(
            this.firstChunk_.Bytes,
            (int) startPosition,
            length);
        return true;
      }

      span = default;
      return false;
    }

    if (this.overflowChunks_ is { Count: > 0 } overflow) {
      var idx = FindOverflowChunkIndex_(overflow, startPosition);
      if (idx >= 0) {
        var chunk = overflow[idx];
        var rel = startPosition - chunk.StartOffset;
        if (rel + length <= chunk.Count) {
          span = new ReadOnlySpan<byte>(chunk.Bytes, (int) rel, length);
          return true;
        }
      }
    }

    span = default;
    return false;
  }

  public void CopyRangeTo(long startPosition, Span<byte> destination) {
    this.AssertNotCompleted_();
    if (startPosition < 0 ||
        startPosition > this.totalBytesWritten_ - destination.Length) {
      throw new ArgumentOutOfRangeException(nameof(startPosition));
    }

    if (destination.IsEmpty) {
      return;
    }

    this.FlushTailChunk_();

    var dstOffset = 0;
    var remaining = destination.Length;
    var chunkStart = 0L;

    if (this.hasFirstChunk_ && this.firstChunk_.Count > 0) {
      if (startPosition < this.firstChunk_.Count) {
        CopyChunkOverlap_(
            this.firstChunk_,
            startPosition,
            destination,
            ref chunkStart,
            ref dstOffset,
            ref remaining);
      } else {
        chunkStart = this.firstChunk_.Count;
      }
    }

    if (remaining > 0 && this.overflowChunks_ is { Count: > 0 } overflow) {
      var startIdx = overflow.Count > 4
          ? Math.Max(0, FindOverflowChunkIndex_(overflow, startPosition))
          : 0;
      for (var i = startIdx; i < overflow.Count; ++i) {
        var chunk = overflow[i];
        if (chunk.Count == 0) {
          continue;
        }

        chunkStart = chunk.StartOffset;
        CopyChunkOverlap_(
            chunk,
            startPosition,
            destination,
            ref chunkStart,
            ref dstOffset,
            ref remaining);
        if (remaining == 0) {
          break;
        }
      }
    }
  }

  private static int FindOverflowChunkIndex_(
      List<ByteChunk> overflow,
      long position) {
    var lo = 0;
    var hi = overflow.Count - 1;
    while (lo <= hi) {
      var mid = lo + ((hi - lo) >> 1);
      var c = overflow[mid];
      if (position < c.StartOffset) {
        hi = mid - 1;
      } else if (position >= c.StartOffset + c.Count) {
        lo = mid + 1;
      } else {
        return mid;
      }
    }

    return -1;
  }

  private static void CopyChunkOverlap_(
      ByteChunk chunk,
      long startPosition,
      Span<byte> destination,
      ref long chunkStart,
      ref int dstOffset,
      ref int remaining) {
    var chunkEnd = chunkStart + chunk.Count;
    if (chunkEnd > startPosition && chunkStart < startPosition + destination.Length) {
      var sliceStart = (int) Math.Max(0, startPosition - chunkStart);
      var available = chunk.Count - sliceStart;
      var toCopy = Math.Min(remaining, available);
      chunk.Bytes.AsSpan(sliceStart, toCopy)
           .CopyTo(destination.Slice(dstOffset, toCopy));
      dstOffset += toCopy;
      remaining -= toCopy;
    }
    chunkStart = chunkEnd;
  }

  public void CompleteAndCopyTo(ISizedWritableStream stream) {
    this.AssertNotCompleted_();
    this.isCompleted_ = true;
    this.FlushTailChunk_();

    try {
      if (this.hasFirstChunk_ && this.firstChunk_.Count > 0) {
        stream.Write(this.firstChunk_.Bytes.AsSpan(0, this.firstChunk_.Count));
      }
      if (this.overflowChunks_ is { Count: > 0 } overflow) {
        for (var i = 0; i < overflow.Count; ++i) {
          var chunk = overflow[i];
          if (chunk.Count > 0) {
            stream.Write(chunk.Bytes.AsSpan(0, chunk.Count));
          }
        }
      }
    } finally {
      this.ReturnPooledChunks_();
    }
  }

  public void CompleteAndCopyToStream(Stream stream) {
    this.AssertNotCompleted_();
    this.isCompleted_ = true;
    this.FlushTailChunk_();

    try {
      if (this.hasFirstChunk_ && this.firstChunk_.Count > 0) {
        stream.Write(this.firstChunk_.Bytes, 0, this.firstChunk_.Count);
      }
      if (this.overflowChunks_ is { Count: > 0 } overflow) {
        for (var i = 0; i < overflow.Count; ++i) {
          var chunk = overflow[i];
          if (chunk.Count > 0) {
            stream.Write(chunk.Bytes, 0, chunk.Count);
          }
        }
      }
    } finally {
      this.ReturnPooledChunks_();
    }
  }

  public void CompleteAndCopyTo(IBufferWriter<byte> destination) {
    this.AssertNotCompleted_();
    this.isCompleted_ = true;
    this.FlushTailChunk_();

    try {
      if (this.hasFirstChunk_ && this.firstChunk_.Count > 0) {
        destination.Write(this.firstChunk_.Bytes.AsSpan(0, this.firstChunk_.Count));
      }
      if (this.overflowChunks_ is { Count: > 0 } overflow) {
        for (var i = 0; i < overflow.Count; ++i) {
          var chunk = overflow[i];
          if (chunk.Count > 0) {
            destination.Write(chunk.Bytes.AsSpan(0, chunk.Count));
          }
        }
      }
    } finally {
      this.ReturnPooledChunks_();
    }
  }

  public byte[] ToArray() {
    this.AssertNotCompleted_();
    this.isCompleted_ = true;
    this.FlushTailChunk_();

    try {
      var total = checked((int) this.totalBytesWritten_);
      if (total == 0) {
        return Array.Empty<byte>();
      }

#if NET8_0_OR_GREATER
      var result = GC.AllocateUninitializedArray<byte>(total);
#else
      var result = new byte[total];
#endif
      var offset = 0;
      if (this.hasFirstChunk_ && this.firstChunk_.Count > 0) {
        Buffer.BlockCopy(this.firstChunk_.Bytes, 0, result, 0, this.firstChunk_.Count);
        offset = this.firstChunk_.Count;
      }
      if (this.overflowChunks_ is { Count: > 0 } overflow) {
        for (var i = 0; i < overflow.Count; ++i) {
          var chunk = overflow[i];
          if (chunk.Count > 0) {
            Buffer.BlockCopy(chunk.Bytes, 0, result, offset, chunk.Count);
            offset += chunk.Count;
          }
        }
      }
      return result;
    } finally {
      this.ReturnPooledChunks_();
    }
  }

  public void CompleteToTransformWriter(
      BinaryTransformHandler transform,
      IBufferWriter<byte> output,
      bool keepFirstChunk = false) {
    this.AssertNotCompleted_();
    this.isCompleted_ = true;
    this.FlushTailChunk_();

    try {
      var totalLen = checked((int) this.totalBytesWritten_);
      if (totalLen == 0) {
        transform(ReadOnlySpan<byte>.Empty, output);
        return;
      }

      if (this.overflowChunks_ is not { Count: > 0 } overflow) {
        transform(this.firstChunk_.Bytes.AsSpan(0, totalLen), output);
        return;
      }

      var rented = ArrayPool<byte>.Shared.Rent(totalLen);
      try {
        var offset = 0;
        if (this.firstChunk_.Count > 0) {
          this.firstChunk_.Bytes.AsSpan(0, this.firstChunk_.Count)
              .CopyTo(rented);
          offset = this.firstChunk_.Count;
        }
        for (var i = 0; i < overflow.Count; ++i) {
          var chunk = overflow[i];
          if (chunk.Count > 0) {
            chunk.Bytes.AsSpan(0, chunk.Count).CopyTo(rented.AsSpan(offset));
            offset += chunk.Count;
          }
        }
        transform(rented.AsSpan(0, totalLen), output);
      } finally {
        ArrayPool<byte>.Shared.Return(rented);
      }
    } finally {
      if (keepFirstChunk) {
        if (this.overflowChunks_ is { Count: > 0 } overflowToReturn) {
          for (var i = 0; i < overflowToReturn.Count; ++i) {
            ArrayPool<byte>.Shared.Return(overflowToReturn[i].Bytes);
          }
          overflowToReturn.Clear();
        }
        this.tailBytes_ = null;
        this.tailCount_ = 0;
        this.tailLength_ = 0;
      } else {
        this.ReturnPooledChunks_();
      }
    }
  }

  public async Task CompleteAndCopyToAsync(
      Stream stream,
      CancellationToken cancellationToken = default) {
    this.AssertNotCompleted_();
    this.isCompleted_ = true;
    this.FlushTailChunk_();

    try {
      if (this.hasFirstChunk_ && this.firstChunk_.Count > 0) {
#if NETSTANDARD2_0
        await stream.WriteAsync(
                        this.firstChunk_.Bytes,
                        0,
                        this.firstChunk_.Count,
                        cancellationToken)
                    .ConfigureAwait(false);
#else
        await stream.WriteAsync(
                        this.firstChunk_.Bytes.AsMemory(0, this.firstChunk_.Count),
                        cancellationToken)
                    .ConfigureAwait(false);
#endif
      }
      if (this.overflowChunks_ is { Count: > 0 } overflow) {
        for (var i = 0; i < overflow.Count; ++i) {
          var chunk = overflow[i];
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

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void FlushTailChunk_() {
    if (this.tailBytes_ == null) {
      return;
    }

    if (this.overflowChunks_ is { Count: > 0 } overflow) {
      var lastIndex = overflow.Count - 1;
      var last = overflow[lastIndex];
      last.Count = this.tailCount_;
      overflow[lastIndex] = last;
    } else {
      this.firstChunk_.Count = this.tailCount_;
    }
  }

  private void AllocateChunk_(int minRequired) {
    this.FlushTailChunk_();

    var requested = Math.Max(this.nextChunkSize_, minRequired);
    var buffer = ArrayPool<byte>.Shared.Rent(requested);
    if (!this.hasFirstChunk_) {
      this.firstChunk_ = new ByteChunk(buffer, 0L);
      this.hasFirstChunk_ = true;
    } else {
      (this.overflowChunks_ ??= []).Add(new ByteChunk(buffer, this.totalBytesWritten_));
    }
    this.tailBytes_ = buffer;
    this.tailCount_ = 0;
    this.tailLength_ = buffer.Length;

    if (this.nextChunkSize_ < MAX_POOLED_CHUNK_SIZE_) {
      this.nextChunkSize_ = Math.Min(
          this.nextChunkSize_ * 2,
          MAX_POOLED_CHUNK_SIZE_);
    }
  }

  private void ReturnPooledChunks_() {
    this.tailBytes_ = null;
    this.tailCount_ = 0;
    this.tailLength_ = 0;

    if (this.hasFirstChunk_) {
      ArrayPool<byte>.Shared.Return(this.firstChunk_.Bytes);
      this.firstChunk_ = default;
      this.hasFirstChunk_ = false;
    }

    if (this.overflowChunks_ is { Count: > 0 } overflow) {
      for (var i = 0; i < overflow.Count; ++i) {
        ArrayPool<byte>.Shared.Return(overflow[i].Bytes);
      }
      overflow.Clear();
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static long GetAlign_(long pos, long amt) {
    if ((amt & (amt - 1)) == 0) {
      return (-pos) & (amt - 1);
    }

    var delta = pos % amt;
    return delta == 0 ? 0 : amt - delta;
  }

  private static int GetIntegerByteCount_(IntegerType integerType)
    => integerType switch {
        IntegerType.Byte or IntegerType.SByte => 1,
        IntegerType.Int16 or IntegerType.UInt16 => 2,
        IntegerType.Int24 or IntegerType.UInt24 => 3,
        IntegerType.Int32 or IntegerType.UInt32 => 4,
        IntegerType.Int64 or IntegerType.UInt64 => 8,
        _ => throw new ArgumentOutOfRangeException(nameof(integerType), integerType, null),
    };

  private static void WriteIntegerToSpan_(
      Span<byte> dst,
      IntegerType integerType,
      bool isOppositeEndianness,
      long value,
      bool allowNegativeUInt64Bits = false) {
    switch (integerType) {
      case IntegerType.Byte: {
        if (value is < 0 or > byte.MaxValue) {
          throw new OverflowException($"Value {value} does not fit in Byte.");
        }
        dst[0] = (byte) value;
        return;
      }
      case IntegerType.SByte: {
        if (value is < sbyte.MinValue or > sbyte.MaxValue) {
          throw new OverflowException($"Value {value} does not fit in SByte.");
        }
        dst[0] = unchecked((byte) (sbyte) value);
        return;
      }
      case IntegerType.Int16: {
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
      case IntegerType.UInt16: {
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
      case IntegerType.Int24: {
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
      case IntegerType.UInt24: {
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
      case IntegerType.Int32: {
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
      case IntegerType.UInt32: {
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
      case IntegerType.Int64: {
        if (BitConverter.IsLittleEndian) {
          BinaryPrimitives.WriteInt64LittleEndian(dst, value);
        } else {
          BinaryPrimitives.WriteInt64BigEndian(dst, value);
        }
        break;
      }
      case IntegerType.UInt64: {
        if (!allowNegativeUInt64Bits && value < 0) {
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