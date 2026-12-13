using System;
using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private bool HasRemainingBytes_(long byteCount)
    => byteCount <= 0 || this.Length - this.Position >= byteCount;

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

  public byte PeekByte() {
    var pos = this.Position;
    try { return this.ReadByte(); } finally { this.Position = pos; }
  }

  public sbyte PeekSByte() {
    var pos = this.Position;
    try { return this.ReadSByte(); } finally { this.Position = pos; }
  }

  public short PeekInt16() {
    var pos = this.Position;
    try { return this.ReadInt16(); } finally { this.Position = pos; }
  }

  public ushort PeekUInt16() {
    var pos = this.Position;
    try { return this.ReadUInt16(); } finally { this.Position = pos; }
  }

  public int PeekInt24() {
    var pos = this.Position;
    try { return this.ReadInt24(); } finally { this.Position = pos; }
  }

  public uint PeekUInt24() {
    var pos = this.Position;
    try { return this.ReadUInt24(); } finally { this.Position = pos; }
  }

  public int PeekInt32() {
    var pos = this.Position;
    try { return this.ReadInt32(); } finally { this.Position = pos; }
  }

  public uint PeekUInt32() {
    var pos = this.Position;
    try { return this.ReadUInt32(); } finally { this.Position = pos; }
  }

  public long PeekInt64() {
    var pos = this.Position;
    try { return this.ReadInt64(); } finally { this.Position = pos; }
  }

  public ulong PeekUInt64() {
    var pos = this.Position;
    try { return this.ReadUInt64(); } finally { this.Position = pos; }
  }

  public float PeekHalf() {
    var pos = this.Position;
    try { return this.ReadHalf(); } finally { this.Position = pos; }
  }

  public float PeekSingle() {
    var pos = this.Position;
    try { return this.ReadSingle(); } finally { this.Position = pos; }
  }

  public double PeekDouble() {
    var pos = this.Position;
    try { return this.ReadDouble(); } finally { this.Position = pos; }
  }

  public void PeekBytes(Span<byte> dst) {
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
}
