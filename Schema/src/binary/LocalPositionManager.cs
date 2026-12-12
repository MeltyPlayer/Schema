using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using schema.util.asserts;
using schema.util.streams;


namespace schema.binary;

public interface IPositionManager : IPositionScopeStack {
  long Position { get; set; }
  long AbsolutePosition { get; }
  long Length { get; }
}

public class StreamPositionManager(ISeekableStream impl) : IPositionManager {
  private readonly Stack<long> positionStack_ = new([0]);

  private readonly Stack<(int positionStackLength, long offset, long length)>
      scopedReadStack_ = new([(1, 0, impl.Length)]);

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => impl.Position - this.BaseOffset;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set {
      var targetAbsolute = this.BaseOffset + value;
      var (_, scopeOffset, _) = this.scopedReadStack_.Peek();
      if (targetAbsolute < scopeOffset) {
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
    get {
      var (_, offset, length) = this.scopedReadStack_.Peek();
      return offset + length - this.BaseOffset;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushPositionScope() {
    this.positionStack_.Push(impl.Position);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopPositionScope() {
    Asserts.True(this.positionStack_.Count >
                 this.scopedReadStack_.Peek().positionStackLength);
    this.positionStack_.Pop();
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

    var (_, parentOffset, parentLength) = this.scopedReadStack_.Peek();
    var parentEnd = parentOffset + parentLength;
    var clampedOffset = Math.Min(Math.Max(offset, parentOffset), parentEnd);
    var remainingInParent = Math.Max(0L, parentEnd - clampedOffset);
    var clampedLength = Math.Min(length, remainingInParent);

    this.scopedReadStack_.Push(
        (this.positionStack_.Count, clampedOffset, clampedLength));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopScopedRead() {
    Asserts.True(this.scopedReadStack_.Count > 1);
    this.scopedReadStack_.Pop();
  }

  public long BaseOffset {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.positionStack_.Peek();
  }
}