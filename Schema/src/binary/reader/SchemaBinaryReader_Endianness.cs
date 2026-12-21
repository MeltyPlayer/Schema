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

  private ushort ReadBomRawBe_(ushort bigEndianBom, out bool isBigEndian) {
    var b0 = this.ReadByte();
    var b1 = this.ReadByte();
    var rawBe = (ushort) ((b0 << 8) | b1);
    if (rawBe == bigEndianBom) {
      isBigEndian = true;
      return rawBe;
    }

    var swapped = (ushort) ((b1 << 8) | b0);
    if (swapped == bigEndianBom) {
      isBigEndian = false;
      return rawBe;
    }

    throw new System.IO.InvalidDataException(
        $"Unexpected BOM bytes 0x{rawBe:X4} (expected 0x{bigEndianBom:X4} or byte-swapped).");
  }

  public Endianness ReadBom(ushort bigEndianBom = 0xFEFF) {
    this.ReadBomRawBe_(bigEndianBom, out var isBigEndian);
    return isBigEndian ? Endianness.BigEndian : Endianness.LittleEndian;
  }

  public void AssertBom(Endianness expectedValue, ushort bigEndianBom = 0xFEFF)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadBom(bigEndianBom));

  public ushort ReadBomUInt16(ushort bigEndianBom = 0xFEFF)
    => this.ReadBomRawBe_(bigEndianBom, out _);

  public void AssertBomUInt16(ushort expectedValue, ushort bigEndianBom = 0xFEFF)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadBomUInt16(bigEndianBom));
}