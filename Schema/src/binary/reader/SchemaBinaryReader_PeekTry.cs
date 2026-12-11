using System;
using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private bool HasRemainingBytes_(long byteCount)
    => byteCount <= 0 || this.Length - this.Position >= byteCount;

  private delegate T PeekReadFunc_<out T>();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private T PeekCore_<T>(PeekReadFunc_<T> read) {
    var pos = this.Position;
    try {
      return read();
    } finally {
      this.Position = pos;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private bool TryReadCore_<T>(
      int byteSize,
      PeekReadFunc_<T> read,
      out T value) {
    if (!this.HasRemainingBytes_(byteSize)) {
      value = default!;
      return false;
    }

    value = read();
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private bool TryPeekCore_<T>(
      int byteSize,
      PeekReadFunc_<T> read,
      out T value) {
    if (!this.HasRemainingBytes_(byteSize)) {
      value = default!;
      return false;
    }

    value = this.PeekCore_(read);
    return true;
  }

  public bool TryReadByte(out byte value)
    => this.TryReadCore_(1, this.ReadByte, out value);

  public bool TryReadSByte(out sbyte value)
    => this.TryReadCore_(1, this.ReadSByte, out value);

  public bool TryReadInt16(out short value)
    => this.TryReadCore_(2, this.ReadInt16, out value);

  public bool TryReadUInt16(out ushort value)
    => this.TryReadCore_(2, this.ReadUInt16, out value);

  public bool TryReadInt24(out int value)
    => this.TryReadCore_(3, this.ReadInt24, out value);

  public bool TryReadUInt24(out uint value)
    => this.TryReadCore_(3, this.ReadUInt24, out value);

  public bool TryReadInt32(out int value)
    => this.TryReadCore_(4, this.ReadInt32, out value);

  public bool TryReadUInt32(out uint value)
    => this.TryReadCore_(4, this.ReadUInt32, out value);

  public bool TryReadInt64(out long value)
    => this.TryReadCore_(8, this.ReadInt64, out value);

  public bool TryReadUInt64(out ulong value)
    => this.TryReadCore_(8, this.ReadUInt64, out value);

  public bool TryReadHalf(out float value)
    => this.TryReadCore_(2, this.ReadHalf, out value);

  public bool TryReadSingle(out float value)
    => this.TryReadCore_(4, this.ReadSingle, out value);

  public bool TryReadDouble(out double value)
    => this.TryReadCore_(8, this.ReadDouble, out value);

  public bool TryReadBytes(Span<byte> dst) {
    if (!this.HasRemainingBytes_(dst.Length)) {
      return false;
    }

    this.ReadBytes(dst);
    return true;
  }

  public byte PeekByte() => this.PeekCore_(this.ReadByte);
  public sbyte PeekSByte() => this.PeekCore_(this.ReadSByte);
  public short PeekInt16() => this.PeekCore_(this.ReadInt16);
  public ushort PeekUInt16() => this.PeekCore_(this.ReadUInt16);
  public int PeekInt24() => this.PeekCore_(this.ReadInt24);
  public uint PeekUInt24() => this.PeekCore_(this.ReadUInt24);
  public int PeekInt32() => this.PeekCore_(this.ReadInt32);
  public uint PeekUInt32() => this.PeekCore_(this.ReadUInt32);
  public long PeekInt64() => this.PeekCore_(this.ReadInt64);
  public ulong PeekUInt64() => this.PeekCore_(this.ReadUInt64);
  public float PeekHalf() => this.PeekCore_(this.ReadHalf);
  public float PeekSingle() => this.PeekCore_(this.ReadSingle);
  public double PeekDouble() => this.PeekCore_(this.ReadDouble);

  public void PeekBytes(Span<byte> dst) {
    var pos = this.Position;
    try {
      this.ReadBytes(dst);
    } finally {
      this.Position = pos;
    }
  }

  public bool TryPeekByte(out byte value)
    => this.TryPeekCore_(1, this.ReadByte, out value);

  public bool TryPeekSByte(out sbyte value)
    => this.TryPeekCore_(1, this.ReadSByte, out value);

  public bool TryPeekInt16(out short value)
    => this.TryPeekCore_(2, this.ReadInt16, out value);

  public bool TryPeekUInt16(out ushort value)
    => this.TryPeekCore_(2, this.ReadUInt16, out value);

  public bool TryPeekInt24(out int value)
    => this.TryPeekCore_(3, this.ReadInt24, out value);

  public bool TryPeekUInt24(out uint value)
    => this.TryPeekCore_(3, this.ReadUInt24, out value);

  public bool TryPeekInt32(out int value)
    => this.TryPeekCore_(4, this.ReadInt32, out value);

  public bool TryPeekUInt32(out uint value)
    => this.TryPeekCore_(4, this.ReadUInt32, out value);

  public bool TryPeekInt64(out long value)
    => this.TryPeekCore_(8, this.ReadInt64, out value);

  public bool TryPeekUInt64(out ulong value)
    => this.TryPeekCore_(8, this.ReadUInt64, out value);

  public bool TryPeekHalf(out float value)
    => this.TryPeekCore_(2, this.ReadHalf, out value);

  public bool TryPeekSingle(out float value)
    => this.TryPeekCore_(4, this.ReadSingle, out value);

  public bool TryPeekDouble(out double value)
    => this.TryPeekCore_(8, this.ReadDouble, out value);

  public bool TryPeekBytes(Span<byte> dst) {
    if (!this.HasRemainingBytes_(dst.Length)) {
      return false;
    }

    this.PeekBytes(dst);
    return true;
  }
}

