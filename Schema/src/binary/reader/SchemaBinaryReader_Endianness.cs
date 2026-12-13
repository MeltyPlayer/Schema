using System.Collections.Generic;
using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  private void InitEndianness_(Endianness? streamEndianness) {
    this.currentEndiannessFrame_ = streamEndianness != null
        ? (EndiannessSource.Stream, streamEndianness.Value)
        : null;
    this.UpdateEndiannessCache_();
  }

  public Endianness Endianness {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.currentEndianness_;
  }

  public bool IsOppositeEndiannessOfSystem {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.isOppositeEndianness_;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushContainerEndianness(Endianness endianness) {
    (this.endiannessStack_ ??= new()).Push(this.currentEndiannessFrame_);
    var next = (EndiannessSource.Container, endianness);
    if (this.currentEndiannessFrame_ == null ||
        EndiannessSource.Container >= this.currentEndiannessFrame_.Value.Source) {
      this.currentEndiannessFrame_ = next;
    }
    this.UpdateEndiannessCache_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushMemberEndianness(Endianness endianness) {
    (this.endiannessStack_ ??= new()).Push(this.currentEndiannessFrame_);
    this.currentEndiannessFrame_ = (EndiannessSource.Member, endianness);
    this.UpdateEndiannessCache_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopEndianness() {
    this.currentEndiannessFrame_ = this.endiannessStack_!.Pop();
    this.UpdateEndiannessCache_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void UpdateEndiannessCache_() {
    var endianness = this.currentEndiannessFrame_?.Endianness ??
                     EndiannessUtil.SystemEndianness;
    this.currentEndianness_ = endianness;
    this.isOppositeEndianness_ = !endianness.MatchesSystem();
  }
}