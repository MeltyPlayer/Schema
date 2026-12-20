using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;

using schema.util.asserts;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  private long AbsolutePositionInternal_ {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.windowBaseAbsPos_ + this.windowPos_;
  }

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.AbsolutePositionInternal_ - this.currentBaseOffset_;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set {
      var targetAbsolute = this.currentBaseOffset_ + value;
      if (targetAbsolute < this.currentScopeOffset_) {
        ThrowSeekBeforeScope_();
      }

      var targetLocal = targetAbsolute - this.windowBaseAbsPos_;
      if ((ulong) (targetLocal - this.windowStartIndex_) <=
          (ulong) (uint) (this.windowValidEnd_ - this.windowStartIndex_)) {
        this.windowPos_ = (int) targetLocal;
        return;
      }

      this.SeekOutOfWindow_(targetAbsolute);
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private static void ThrowSeekBeforeScope_()
    => throw new ArgumentOutOfRangeException(
        "value",
        "Cannot seek before the current scoped read bounds.");

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void SeekOutOfWindow_(long targetAbsolute) {
    if (this.isArrayBacked_ || this.hasDirectMemory_) {
      this.windowPos_ = checked((int) (targetAbsolute - this.windowBaseAbsPos_));
      return;
    }

    if (!this.isSeekable_) {
      var curAbs = this.AbsolutePositionInternal_;
      if (targetAbsolute < curAbs) {
        throw new NotSupportedException(
            "Cannot seek backwards on a non-seekable stream.");
      }

      if (targetAbsolute > this.currentScopeEnd_) {
        throw new EndOfStreamException();
      }

      var skip = targetAbsolute - (this.windowBaseAbsPos_ + this.windowValidEnd_);
      this.windowBaseAbsPos_ += this.windowValidEnd_;
      this.windowStartIndex_ = 0;
      this.windowPos_ = 0;
      this.windowValidEnd_ = 0;
      this.windowAvailableEnd_ = 0;

      var buf = this.readAheadBuf_ ??=
          ArrayPool<byte>.Shared.Rent(READ_AHEAD_BUFFER_SIZE_);
      while (skip > 0) {
        var chunk = (int) Math.Min(skip, buf.Length);
        var read = this.ReadOnceFromSource_(buf, 0, chunk);
        if (read <= 0) {
          throw new EndOfStreamException();
        }
        this.windowBaseAbsPos_ += read;
        skip -= read;
      }
      return;
    }

    if (this.rawStream_ != null) {
      this.rawStream_.Position = targetAbsolute;
    } else {
      this.baseStream_!.Position = targetAbsolute;
    }
    this.windowStartIndex_ = 0;
    this.windowBaseAbsPos_ = targetAbsolute;
    this.windowPos_ = 0;
    this.windowValidEnd_ = 0;
    this.windowAvailableEnd_ = 0;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertPosition(long expectedPosition) {
    SchemaBinaryReader.Assert_(expectedPosition, this.Position);
  }

  public long Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get {
      if (this.IsUnboundedNonSeekableScope_) {
        ThrowNonSeekableLength_();
      }

      return this.currentScopeEnd_ - this.currentBaseOffset_;
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private static void ThrowNonSeekableLength_()
    => throw new NotSupportedException(
        "Length is not available on a non-seekable stream outside a bounded scoped read.");

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long GetAbsolutePosition() => this.AbsolutePositionInternal_;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushBasePositionScope() {
    (this.positionStack_ ??= new()).Push(this.currentBaseOffset_);
    this.currentBaseOffset_ = this.AbsolutePositionInternal_;
    ++this.positionStackCount_;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopBasePositionScope() {
    Asserts.True(
        this.positionStackCount_ > this.currentScopeMinPositionStackCount_);
    this.currentBaseOffset_ = this.positionStack_!.Pop();
    --this.positionStackCount_;
  }

  private void PushScopedReadAbsolute_(long offset, long length) {
    if (offset < 0) {
      throw new ArgumentOutOfRangeException(nameof(offset),
                                            "Offset cannot be less than zero.");
    }

    if (length < 0) {
      throw new ArgumentOutOfRangeException(nameof(length),
                                            "Length cannot be less than zero.");
    }

    var parentOffset = this.currentScopeOffset_;
    var parentEnd = this.currentScopeEnd_;
    var clampedOffset = Math.Min(Math.Max(offset, parentOffset), parentEnd);
    var remainingInParent = Math.Max(0L, parentEnd - clampedOffset);
    var clampedLength = Math.Min(length, remainingInParent);

    (this.scopedReadStack_ ??= new()).Push(
        (this.currentScopeMinPositionStackCount_,
         parentOffset,
         parentEnd - parentOffset));
    this.currentScopeMinPositionStackCount_ = this.positionStackCount_;
    this.currentScopeOffset_ = clampedOffset;
    this.currentScopeEnd_ = clampedOffset + clampedLength;
    this.RecomputeWindowAvailableEnd_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void PopScopedRead_() {
    Asserts.True(
        this.scopedReadStack_ != null && this.scopedReadStack_.Count > 0);
    var (minPosCount, prevOffset, prevLength) = this.scopedReadStack_!.Pop();
    this.currentScopeMinPositionStackCount_ = minPosCount;
    this.currentScopeOffset_ = prevOffset;
    this.currentScopeEnd_ = prevOffset + prevLength;
    this.RecomputeWindowAvailableEnd_();
  }

  public bool Eof {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get {
      if (this.windowPos_ < this.windowAvailableEnd_) {
        return false;
      }

      if (this.IsUnboundedNonSeekableScope_) {
        return this.IsEofUnboundedNonSeekableSlow_();
      }

      return this.AbsolutePositionInternal_ >= this.currentScopeEnd_;
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private bool IsEofUnboundedNonSeekableSlow_() {
    this.RefillWindowAtCurrentPos_();
    return this.windowAvailableEnd_ <= this.windowPos_;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertNotEof() {
    if (this.Eof) {
      if (this.IsUnboundedNonSeekableScope_) {
        throw new EndOfStreamException(
            $"Attempted to read past the end of the stream at position '{this.Position}'.");
      }

      ThrowEof_(this.Position, this.Length);
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private static void ThrowEof_(long position, long length)
    => throw new EndOfStreamException(
        $"Attempted to read past the end of the stream: position '{position}' of stream length '{length}'");

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Align(uint amt) => this.Align(amt, 0);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Align(uint amt, byte fillByte) {
    if (amt == 0) {
      throw new ArgumentOutOfRangeException(nameof(amt));
    }

    if (amt == 1) {
      return;
    }

    var pos = this.Position;
    if ((amt & (amt - 1)) == 0) {
      var delta = (uint) ((-pos) & (amt - 1));
      if (delta != 0) {
        this.SkipPadding(delta, fillByte);
      }
      return;
    }

    var rem = pos % amt;
    if (rem < 0) {
      rem += amt;
    }

    if (rem != 0) {
      this.SkipPadding(amt - rem, fillByte);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SkipPadding(long count, byte fillByte = 0) {
    if (count < 0) {
      throw new ArgumentOutOfRangeException(nameof(count));
    }

    if (count == 0) {
      return;
    }

    if (!this.validationOptions_.ValidatePadding) {
      this.Position += count;
      return;
    }

    this.ValidatePaddingSlow_(count, fillByte);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void ValidatePaddingSlow_(long count, byte fillByte) {
    this.AssertCanReadElements_(count, 1);
    var remaining = count;
    while (remaining > 0) {
      var avail = this.windowAvailableEnd_ - this.windowPos_;
      if (avail <= 0) {
        var b = this.ReadByte();
        if (b != fillByte) {
          SchemaBinaryReader.Assert_(fillByte, b);
        }
        --remaining;
        continue;
      }

      var chunk = (int) Math.Min(remaining, avail);
      var span = new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, chunk);
#if NET8_0_OR_GREATER
      var mismatch = span.IndexOfAnyExcept(fillByte);
      if (mismatch >= 0) {
        this.windowPos_ += mismatch + 1;
        SchemaBinaryReader.Assert_(fillByte, span[mismatch]);
      }
#else
      for (var i = 0; i < span.Length; ++i) {
        if (span[i] != fillByte) {
          this.windowPos_ += i + 1;
          SchemaBinaryReader.Assert_(fillByte, span[i]);
        }
      }
#endif
      this.windowPos_ += chunk;
      remaining -= chunk;
    }
  }
}