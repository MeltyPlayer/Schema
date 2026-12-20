using System.Collections.Generic;
using System.Runtime.CompilerServices;


namespace schema.binary;

internal struct EndiannessStackCore {
  private (EndiannessSource Source, Endianness Endianness)? currentFrame_;
  private Stack<(EndiannessSource Source, Endianness Endianness)?>?
      endiannessStack_;

  public void Init(Endianness? streamEndianness) {
    this.currentFrame_ = streamEndianness != null
        ? (EndiannessSource.Stream, streamEndianness.Value)
        : null;
    this.UpdateReverse_();
  }

  public Endianness Endianness {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.currentFrame_?.Endianness ?? EndiannessUtil.SystemEndianness;
  }

  public bool IsOppositeEndiannessOfSystem { get; private set; }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushContainerEndianness(Endianness endianness) {
    var prev = this.currentFrame_;
    (this.endiannessStack_ ??= new()).Push(prev);
    this.currentFrame_ = PickSuperior_(
        prev,
        (EndiannessSource.Container, endianness));
    this.UpdateReverse_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushMemberEndianness(Endianness endianness) {
    (this.endiannessStack_ ??= new()).Push(this.currentFrame_);
    this.currentFrame_ = (EndiannessSource.Member, endianness);
    this.UpdateReverse_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopEndianness() {
    this.currentFrame_ = this.endiannessStack_!.Pop();
    this.UpdateReverse_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public (EndiannessSource Source, Endianness Endianness)? PeekFrame()
    => this.currentFrame_;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushFrame(
      (EndiannessSource Source, Endianness Endianness)? frame) {
    (this.endiannessStack_ ??= new()).Push(this.currentFrame_);
    this.currentFrame_ = frame;
    this.UpdateReverse_();
  }

  public void Reset(Endianness? streamEndianness) {
    this.endiannessStack_?.Clear();
    this.currentFrame_ = streamEndianness != null
        ? (EndiannessSource.Stream, streamEndianness.Value)
        : null;
    this.UpdateReverse_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void UpdateReverse_()
    => this.IsOppositeEndiannessOfSystem = !this.Endianness.MatchesSystem();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static (EndiannessSource, Endianness)? PickSuperior_(
      (EndiannessSource, Endianness)? prev,
      (EndiannessSource, Endianness) next) {
    if (prev == null) {
      return next;
    }

    var prevSource = prev.Value.Item1;
    var nextSource = next.Item1;
    if (nextSource >= prevSource) {
      return next;
    }

    return prev;
  }
}

public class EndiannessStackImpl : IEndiannessStack {
  private EndiannessStackCore core_;

  public EndiannessStackImpl(Endianness? streamEndianness)
    => this.core_.Init(streamEndianness);

  public Endianness Endianness {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.core_.Endianness;
  }

  public bool IsOppositeEndiannessOfSystem =>
      this.core_.IsOppositeEndiannessOfSystem;

  /// <summary>
  ///   Pushes a container's endianness. This will override the reader/writer
  ///   endianness, but will be overwritten by the field endianness if those
  ///   were already pushed.
  /// </summary>
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushContainerEndianness(Endianness endianness)
    => this.core_.PushContainerEndianness(endianness);

  /// <summary>
  ///   Pushes a field's endianness. This will override any other
  ///   endiannesses that were previously pushed.
  /// </summary>
  /// <param name="endianness"></param>
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushMemberEndianness(Endianness endianness)
    => this.core_.PushMemberEndianness(endianness);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopEndianness() => this.core_.PopEndianness();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal (EndiannessSource Source, Endianness Endianness)? PeekFrame()
    => this.core_.PeekFrame();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal void PushFrame(
      (EndiannessSource Source, Endianness Endianness)? frame)
    => this.core_.PushFrame(frame);

  internal void Reset(Endianness? streamEndianness)
    => this.core_.Reset(streamEndianness);
}

