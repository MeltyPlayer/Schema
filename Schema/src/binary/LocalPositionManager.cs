using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using schema.util.asserts;
using schema.util.streams;


namespace schema.binary;

public interface IPositionManager : IBasePositionScopeStack {
  long Position { get; set; }
  long AbsolutePosition { get; }
  long Length { get; }
}

public class StreamPositionManager(ISeekableStream impl) : IPositionManager {
  private Stack<long>? positionStack_;
  private Stack<(int positionStackLength, long offset, long length)>?
      scopedReadStack_;

  private long currentBaseOffset_;
  private int positionStackCount_ = 1;
  private long currentScopeOffset_;
  private long currentScopeEnd_ = impl.Length;
  private int currentScopeMinPositionStackCount_ = 1;

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => impl.Position - this.currentBaseOffset_;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set {
      var targetAbsolute = this.currentBaseOffset_ + value;
      if (targetAbsolute < this.currentScopeOffset_) {
        throw new ArgumentOutOfRangeException(
            nameof(value),
            "Cannot seek before the current scoped read bounds.");
      }

      impl.Position = targetAbsolute;
    }
  }

  public long AbsolutePosition {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => impl.Position;
  }

  public long Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.currentScopeEnd_ - this.currentBaseOffset_;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushBasePositionScope() {
    var baseOffset = impl.Position;
    (this.positionStack_ ??= new()).Push(this.currentBaseOffset_);
    this.currentBaseOffset_ = baseOffset;
    ++this.positionStackCount_;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopBasePositionScope() {
    Asserts.True(
        this.positionStackCount_ > this.currentScopeMinPositionStackCount_);
    this.currentBaseOffset_ = this.positionStack_!.Pop();
    --this.positionStackCount_;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushScopedRead(long offset, long length) {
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
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopScopedRead() {
    Asserts.True(
        this.scopedReadStack_ != null && this.scopedReadStack_.Count > 0);
    var (minPosCount, prevOffset, prevLength) = this.scopedReadStack_!.Pop();
    this.currentScopeMinPositionStackCount_ = minPosCount;
    this.currentScopeOffset_ = prevOffset;
    this.currentScopeEnd_ = prevOffset + prevLength;
  }

  public long BaseOffset {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.currentBaseOffset_;
  }
}