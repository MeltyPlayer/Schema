using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter : IEndiannessStack {
  public Endianness Endianness {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Endianness;
  }

  public bool IsOppositeEndiannessOfSystem {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.IsOppositeEndiannessOfSystem;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushContainerEndianness(Endianness endianness)
    => this.impl_.PushContainerEndianness(endianness);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushMemberEndianness(Endianness endianness)
    => this.impl_.PushMemberEndianness(endianness);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopEndianness() => this.impl_.PopEndianness();

  public void WriteBom(Endianness value, ushort bigEndianBom = 0xFEFF) {
    var hi = (byte) (bigEndianBom >> 8);
    var lo = (byte) bigEndianBom;
    if (value == Endianness.BigEndian) {
      this.WriteByte(hi);
      this.WriteByte(lo);
    } else {
      this.WriteByte(lo);
      this.WriteByte(hi);
    }
  }

  public void WriteBomUInt16(ushort value, ushort bigEndianBom = 0xFEFF) {
    var swapped = (ushort) ((bigEndianBom >> 8) | (bigEndianBom << 8));
    if (value != bigEndianBom && value != swapped) {
      throw new System.IO.InvalidDataException(
          $"BOM value 0x{value:X4} does not match expected BOM 0x{bigEndianBom:X4} or byte-swapped 0x{swapped:X4}.");
    }

    this.WriteByte((byte) (value >> 8));
    this.WriteByte((byte) value);
  }
}