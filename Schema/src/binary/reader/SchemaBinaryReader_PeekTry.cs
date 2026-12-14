using System;
using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private bool HasRemainingBytes_(long byteCount) {
    if (byteCount <= 0) {
      return true;
    }

    if (this.windowAvailableEnd_ - this.windowPos_ >= byteCount) {
      return true;
    }

    if (this.IsUnboundedNonSeekableScope_) {
      return byteCount <= READ_AHEAD_BUFFER_SIZE_ &&
             this.EnsureBufferedForPeek_((int) byteCount);
    }

    return this.RemainingInCurrentScopeOrMax_ >= byteCount;
  }

  public bool TryReadByte(out byte value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) {
      value = default;
      return false;
    }
    value = this.ReadByte();
    return true;
  }

  public bool TryReadSByte(out sbyte value) {
    if (!this.HasRemainingBytes_(sizeof(sbyte))) {
      value = default;
      return false;
    }
    value = this.ReadSByte();
    return true;
  }

  public bool TryReadInt16(out short value) {
    if (!this.HasRemainingBytes_(sizeof(short))) {
      value = default;
      return false;
    }
    value = this.ReadInt16();
    return true;
  }

  public bool TryReadUInt16(out ushort value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) {
      value = default;
      return false;
    }
    value = this.ReadUInt16();
    return true;
  }

  public bool TryReadInt24(out int value) {
    if (!this.HasRemainingBytes_(3)) {
      value = default;
      return false;
    }
    value = this.ReadInt24();
    return true;
  }

  public bool TryReadUInt24(out uint value) {
    if (!this.HasRemainingBytes_(3)) {
      value = default;
      return false;
    }
    value = this.ReadUInt24();
    return true;
  }

  public bool TryReadInt32(out int value) {
    if (!this.HasRemainingBytes_(sizeof(int))) {
      value = default;
      return false;
    }
    value = this.ReadInt32();
    return true;
  }

  public bool TryReadUInt32(out uint value) {
    if (!this.HasRemainingBytes_(sizeof(uint))) {
      value = default;
      return false;
    }
    value = this.ReadUInt32();
    return true;
  }

  public bool TryReadInt64(out long value) {
    if (!this.HasRemainingBytes_(sizeof(long))) {
      value = default;
      return false;
    }
    value = this.ReadInt64();
    return true;
  }

  public bool TryReadUInt64(out ulong value) {
    if (!this.HasRemainingBytes_(sizeof(ulong))) {
      value = default;
      return false;
    }
    value = this.ReadUInt64();
    return true;
  }

  public bool TryReadHalf(out float value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) {
      value = default;
      return false;
    }
    value = this.ReadHalf();
    return true;
  }

  public bool TryReadSingle(out float value) {
    if (!this.HasRemainingBytes_(sizeof(float))) {
      value = default;
      return false;
    }
    value = this.ReadSingle();
    return true;
  }

  public bool TryReadDouble(out double value) {
    if (!this.HasRemainingBytes_(sizeof(double))) {
      value = default;
      return false;
    }
    value = this.ReadDouble();
    return true;
  }

  public bool TryReadBytes(Span<byte> dst) {
    if (!this.HasRemainingBytes_(dst.Length)) {
      return false;
    }

    this.ReadBytes(dst);
    return true;
  }

  private T PeekWithPos_<T>(int byteSize, Func<SchemaBinaryReader, T> read) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(byteSize);
    }
    var pos = this.Position;
    try { return read(this); } finally { this.Position = pos; }
  }

  public byte PeekByte() => this.PeekWithPos_(sizeof(byte), static r => r.ReadByte());
  public sbyte PeekSByte() => this.PeekWithPos_(sizeof(sbyte), static r => r.ReadSByte());
  public short PeekInt16() => this.PeekWithPos_(sizeof(short), static r => r.ReadInt16());
  public ushort PeekUInt16() => this.PeekWithPos_(sizeof(ushort), static r => r.ReadUInt16());
  public int PeekInt24() => this.PeekWithPos_(3, static r => r.ReadInt24());
  public uint PeekUInt24() => this.PeekWithPos_(3, static r => r.ReadUInt24());
  public int PeekInt32() => this.PeekWithPos_(sizeof(int), static r => r.ReadInt32());
  public uint PeekUInt32() => this.PeekWithPos_(sizeof(uint), static r => r.ReadUInt32());
  public long PeekInt64() => this.PeekWithPos_(sizeof(long), static r => r.ReadInt64());
  public ulong PeekUInt64() => this.PeekWithPos_(sizeof(ulong), static r => r.ReadUInt64());
  public float PeekHalf() => this.PeekWithPos_(sizeof(ushort), static r => r.ReadHalf());
  public float PeekSingle() => this.PeekWithPos_(sizeof(float), static r => r.ReadSingle());
  public double PeekDouble() => this.PeekWithPos_(sizeof(double), static r => r.ReadDouble());

  public void PeekBytes(Span<byte> dst) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(dst.Length);
    }
    var pos = this.Position;
    try {
      this.ReadBytes(dst);
    } finally {
      this.Position = pos;
    }
  }

  public bool TryPeekByte(out byte value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) { value = default; return false; }
    value = this.PeekByte();
    return true;
  }

  public bool TryPeekSByte(out sbyte value) {
    if (!this.HasRemainingBytes_(sizeof(sbyte))) { value = default; return false; }
    value = this.PeekSByte();
    return true;
  }

  public bool TryPeekInt16(out short value) {
    if (!this.HasRemainingBytes_(sizeof(short))) { value = default; return false; }
    value = this.PeekInt16();
    return true;
  }

  public bool TryPeekUInt16(out ushort value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) { value = default; return false; }
    value = this.PeekUInt16();
    return true;
  }

  public bool TryPeekInt24(out int value) {
    if (!this.HasRemainingBytes_(3)) { value = default; return false; }
    value = this.PeekInt24();
    return true;
  }

  public bool TryPeekUInt24(out uint value) {
    if (!this.HasRemainingBytes_(3)) { value = default; return false; }
    value = this.PeekUInt24();
    return true;
  }

  public bool TryPeekInt32(out int value) {
    if (!this.HasRemainingBytes_(sizeof(int))) { value = default; return false; }
    value = this.PeekInt32();
    return true;
  }

  public bool TryPeekUInt32(out uint value) {
    if (!this.HasRemainingBytes_(sizeof(uint))) { value = default; return false; }
    value = this.PeekUInt32();
    return true;
  }

  public bool TryPeekInt64(out long value) {
    if (!this.HasRemainingBytes_(sizeof(long))) { value = default; return false; }
    value = this.PeekInt64();
    return true;
  }

  public bool TryPeekUInt64(out ulong value) {
    if (!this.HasRemainingBytes_(sizeof(ulong))) { value = default; return false; }
    value = this.PeekUInt64();
    return true;
  }

  public bool TryPeekHalf(out float value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) { value = default; return false; }
    value = this.PeekHalf();
    return true;
  }

  public bool TryPeekSingle(out float value) {
    if (!this.HasRemainingBytes_(sizeof(float))) { value = default; return false; }
    value = this.PeekSingle();
    return true;
  }

  public bool TryPeekDouble(out double value) {
    if (!this.HasRemainingBytes_(sizeof(double))) { value = default; return false; }
    value = this.PeekDouble();
    return true;
  }

  public bool TryPeekBytes(Span<byte> dst) {
    if (!this.HasRemainingBytes_(dst.Length)) {
      return false;
    }

    this.PeekBytes(dst);
    return true;
  }

  public bool TryReadULeb128(out ulong value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }

    var pos = this.Position;
    ulong result = 0;
    var shift = 0;
    while (!this.Eof && shift < 64) {
      var b = this.ReadByte();
      result |= ((ulong) (b & 0x7F)) << shift;
      if ((b & 0x80) == 0) {
        value = result;
        return true;
      }

      shift += 7;
    }

    this.Position = pos;
    value = default;
    return false;
  }

  public bool TryReadSLeb128(out long value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }

    var pos = this.Position;
    long result = 0;
    var shift = 0;
    while (!this.Eof && shift < 64) {
      var b = this.ReadByte();
      result |= ((long) (b & 0x7F)) << shift;
      shift += 7;
      if ((b & 0x80) == 0) {
        if (shift < 64 && (b & 0x40) != 0) {
          result |= -1L << shift;
        }
        value = result;
        return true;
      }
    }

    this.Position = pos;
    value = default;
    return false;
  }

  public bool TryReadVlq(out ulong value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }

    var pos = this.Position;
    ulong result = 0;
    var byteCount = 0;
    while (!this.Eof) {
      if (result > (ulong.MaxValue >> 7)) {
        break;
      }
      var b = this.ReadByte();
      result = (result << 7) | (ulong) (b & 0x7F);
      if ((b & 0x80) == 0) {
        value = result;
        return true;
      }
      if (++byteCount >= 10) {
        break;
      }
    }

    this.Position = pos;
    value = default;
    return false;
  }

  public bool TryReadZigZag32(out int value) {
    if (!this.TryReadULeb128(out var raw) || raw > uint.MaxValue) {
      value = default;
      return false;
    }

    var u = (uint) raw;
    value = unchecked((int) ((u >> 1) ^ (uint) -(int) (u & 1u)));
    return true;
  }

  public bool TryReadZigZag64(out long value) {
    if (!this.TryReadULeb128(out var u)) {
      value = default;
      return false;
    }

    value = unchecked((long) ((u >> 1) ^ (ulong) (-(long) (u & 1UL))));
    return true;
  }

  public bool TryReadDecimal(out decimal value) {
    if (!this.HasRemainingBytes_(16)) {
      value = default;
      return false;
    }
    value = this.ReadDecimal();
    return true;
  }

  public bool TryReadUNorm8(out float value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) {
      value = default;
      return false;
    }
    value = this.ReadUNorm8();
    return true;
  }

  public bool TryReadSNorm8(out float value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) {
      value = default;
      return false;
    }
    value = this.ReadSNorm8();
    return true;
  }

  public bool TryReadUNorm16(out float value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) {
      value = default;
      return false;
    }
    value = this.ReadUNorm16();
    return true;
  }

  public bool TryReadSNorm16(out float value) {
    if (!this.HasRemainingBytes_(sizeof(short))) {
      value = default;
      return false;
    }
    value = this.ReadSNorm16();
    return true;
  }

  public ulong PeekULeb128() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.ReadULeb128(); } finally { this.Position = pos; }
  }

  public long PeekSLeb128() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.ReadSLeb128(); } finally { this.Position = pos; }
  }

  public ulong PeekVlq() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.ReadVlq(); } finally { this.Position = pos; }
  }

  public int PeekZigZag32() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(5);
    }
    var pos = this.Position;
    try { return this.ReadZigZag32(); } finally { this.Position = pos; }
  }

  public long PeekZigZag64() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.ReadZigZag64(); } finally { this.Position = pos; }
  }

  public decimal PeekDecimal() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(16);
    }
    var pos = this.Position;
    try { return this.ReadDecimal(); } finally { this.Position = pos; }
  }

  public float PeekUNorm8() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(1);
    }
    var pos = this.Position;
    try { return this.ReadUNorm8(); } finally { this.Position = pos; }
  }

  public float PeekSNorm8() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(1);
    }
    var pos = this.Position;
    try { return this.ReadSNorm8(); } finally { this.Position = pos; }
  }

  public float PeekUNorm16() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(2);
    }
    var pos = this.Position;
    try { return this.ReadUNorm16(); } finally { this.Position = pos; }
  }

  public float PeekSNorm16() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(2);
    }
    var pos = this.Position;
    try { return this.ReadSNorm16(); } finally { this.Position = pos; }
  }

  public bool TryPeekULeb128(out ulong value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.TryReadULeb128(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekSLeb128(out long value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.TryReadSLeb128(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekVlq(out ulong value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.TryReadVlq(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekZigZag32(out int value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(5);
    }
    var pos = this.Position;
    try { return this.TryReadZigZag32(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekZigZag64(out long value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.TryReadZigZag64(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekDecimal(out decimal value) {
    if (!this.HasRemainingBytes_(16)) { value = default; return false; }
    value = this.PeekDecimal();
    return true;
  }

  public bool TryPeekUNorm8(out float value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) { value = default; return false; }
    value = this.PeekUNorm8();
    return true;
  }

  public bool TryPeekSNorm8(out float value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) { value = default; return false; }
    value = this.PeekSNorm8();
    return true;
  }

  public bool TryPeekUNorm16(out float value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) { value = default; return false; }
    value = this.PeekUNorm16();
    return true;
  }

  public bool TryPeekSNorm16(out float value) {
    if (!this.HasRemainingBytes_(sizeof(short))) { value = default; return false; }
    value = this.PeekSNorm16();
    return true;
  }
}
