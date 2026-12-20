using System;
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;

using schema.util;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt24(int value)
    => this.WriteUInt24((uint) value);

  public void WriteInt24s(ReadOnlySpan<int> values) {
    if (values.IsEmpty) {
      return;
    }

    Span<byte> scratch = stackalloc byte[255]; // 85 * 3
    var isLittleEndian = this.Endianness == Endianness.LittleEndian;
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(85, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        WriteInt24Bytes_((uint) values[offset + i], isLittleEndian, scratch.Slice(i * 3, 3));
      }

      this.impl_.WriteBytes(scratch.Slice(0, batch * 3));
      offset += batch;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt24(uint value) {
    var isLittleEndian = this.Endianness == Endianness.LittleEndian;
#if NET8_0_OR_GREATER
    if (this.impl_.TryGetWriteSpan(3, out var span)) {
      WriteInt24Bytes_(value, isLittleEndian, span);
      this.impl_.AdvanceWriteSpan(3);
      return;
    }
#endif
    Span<byte> bytes = stackalloc byte[3];
    WriteInt24Bytes_(value, isLittleEndian, bytes);
    this.impl_.WriteBytes(bytes);
  }

  public void WriteUInt24s(ReadOnlySpan<uint> values) {
    if (values.IsEmpty) {
      return;
    }

    Span<byte> scratch = stackalloc byte[255]; // 85 * 3
    var isLittleEndian = this.Endianness == Endianness.LittleEndian;
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(85, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        WriteInt24Bytes_(values[offset + i], isLittleEndian, scratch.Slice(i * 3, 3));
      }

      this.impl_.WriteBytes(scratch.Slice(0, batch * 3));
      offset += batch;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static void WriteInt24Bytes_(uint value, bool isLittleEndian, Span<byte> bytes) {
    if (isLittleEndian) {
      bytes[0] = (byte) value;
      bytes[1] = (byte) (value >> 8);
      bytes[2] = (byte) (value >> 16);
    } else {
      bytes[0] = (byte) (value >> 16);
      bytes[1] = (byte) (value >> 8);
      bytes[2] = (byte) value;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteHalf(float value) {
#if NET6_0_OR_GREATER
    var half = (Half) value;
#else
    var half = new Half(value);
#endif
    this.impl_.WriteScalar2(Unsafe.As<Half, ushort>(ref half));
  }

  public void WriteHalves(ReadOnlySpan<float> values) {
    if (values.IsEmpty) {
      return;
    }

    Span<ushort> scratch = stackalloc ushort[128];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(scratch.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
#if NET6_0_OR_GREATER
        var half = (Half) values[offset + i];
#else
        var half = new Half(values[offset + i]);
#endif
        scratch[i] = Unsafe.As<Half, ushort>(ref half);
      }

      this.impl_.WriteAndFlip<ushort>(scratch.Slice(0, batch));
      offset += batch;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUNorm8(float value) {
    var clamped = Math.Min(Math.Max(value, 0f), 1f);
#if NET8_0_OR_GREATER
    var un8 = (byte) MathF.Round(clamped * 255f);
#else
    var un8 = (byte) Math.Round(clamped * 255f);
#endif
    this.WriteByte(un8);
  }

  public void WriteUNorm8s(ReadOnlySpan<float> values) {
    if (values.IsEmpty) {
      return;
    }

    Span<byte> scratch = stackalloc byte[256];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(scratch.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        var clamped = Math.Min(Math.Max(values[offset + i], 0f), 1f);
#if NET8_0_OR_GREATER
        scratch[i] = (byte) MathF.Round(clamped * 255f);
#else
        scratch[i] = (byte) Math.Round(clamped * 255f);
#endif
      }

      this.impl_.WriteBytes(scratch.Slice(0, batch));
      offset += batch;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSNorm8(float value) {
    var clamped = Math.Min(Math.Max(value, -1f), 1f);
#if NET8_0_OR_GREATER
    var sn8 = (byte) (sbyte) MathF.Round(clamped * 127f);
#else
    var sn8 = (byte) (sbyte) Math.Round(clamped * 127f);
#endif
    this.WriteByte(sn8);
  }

  public void WriteSNorm8s(ReadOnlySpan<float> values) {
    if (values.IsEmpty) {
      return;
    }

    Span<byte> scratch = stackalloc byte[256];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(scratch.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        var clamped = Math.Min(Math.Max(values[offset + i], -1f), 1f);
#if NET8_0_OR_GREATER
        scratch[i] = (byte) (sbyte) MathF.Round(clamped * 127f);
#else
        scratch[i] = (byte) (sbyte) Math.Round(clamped * 127f);
#endif
      }

      this.impl_.WriteBytes(scratch.Slice(0, batch));
      offset += batch;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUNorm16(float value) {
    var clamped = Math.Min(Math.Max(value, 0f), 1f);
#if NET8_0_OR_GREATER
    var un16 = (ushort) MathF.Round(clamped * 65535f);
#else
    var un16 = (ushort) Math.Round(clamped * 65535f);
#endif
    this.WriteUInt16(un16);
  }

  public void WriteUNorm16s(ReadOnlySpan<float> values) {
    if (values.IsEmpty) {
      return;
    }

    Span<ushort> scratch = stackalloc ushort[128];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(scratch.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        var clamped = Math.Min(Math.Max(values[offset + i], 0f), 1f);
#if NET8_0_OR_GREATER
        scratch[i] = (ushort) MathF.Round(clamped * 65535f);
#else
        scratch[i] = (ushort) Math.Round(clamped * 65535f);
#endif
      }

      this.impl_.WriteAndFlip<ushort>(scratch.Slice(0, batch));
      offset += batch;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSNorm16(float value) {
    var clamped = Math.Min(Math.Max(value, -1f), 1f);
#if NET8_0_OR_GREATER
    var sn16 = (short) MathF.Round(clamped * 32767f);
#else
    var sn16 = (short) Math.Round(clamped * 32767f);
#endif
    this.WriteInt16(sn16);
  }

  public void WriteSNorm16s(ReadOnlySpan<float> values) {
    if (values.IsEmpty) {
      return;
    }

    Span<short> scratch = stackalloc short[128];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(scratch.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        var clamped = Math.Min(Math.Max(values[offset + i], -1f), 1f);
#if NET8_0_OR_GREATER
        scratch[i] = (short) MathF.Round(clamped * 32767f);
#else
        scratch[i] = (short) Math.Round(clamped * 32767f);
#endif
      }

      this.impl_.WriteAndFlip<short>(scratch.Slice(0, batch));
      offset += batch;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static int EncodeULeb128_(ulong value, Span<byte> dst) {
    var idx = 0;
    do {
      var b = (byte) (value & 0x7F);
      value >>= 7;
      if (value != 0) {
        b |= 0x80;
      }
      dst[idx++] = b;
    } while (value != 0);
    return idx;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static int EncodeSLeb128_(long value, Span<byte> dst) {
    var idx = 0;
    while (true) {
      var b = (byte) (value & 0x7F);
      value >>= 7;
      var signBitSet = (b & 0x40) != 0;
      if ((value == 0 && !signBitSet) || (value == -1 && signBitSet)) {
        dst[idx++] = b;
        return idx;
      }

      dst[idx++] = (byte) (b | 0x80);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static int EncodeVlq_(ulong value, Span<byte> dst10) {
    var idx = 9;
    dst10[idx] = (byte) (value & 0x7F);
    value >>= 7;
    while (value != 0) {
      dst10[--idx] = (byte) ((value & 0x7F) | 0x80);
      value >>= 7;
    }
    return idx;
  }

  public void WriteULeb128(ulong value) {
#if NET8_0_OR_GREATER
    if (this.impl_.TryGetWriteSpan(10, out var direct)) {
      this.impl_.AdvanceWriteSpan(EncodeULeb128_(value, direct));
      return;
    }
#endif
    Span<byte> buf = stackalloc byte[10];
    var len = EncodeULeb128_(value, buf);
    this.impl_.WriteBytes(buf.Slice(0, len));
  }

  public void WriteULeb128s(ReadOnlySpan<ulong> values) {
    if (values.IsEmpty) {
      return;
    }
    Span<byte> buf = stackalloc byte[256];
    var pos = 0;
    foreach (var value in values) {
      if (pos > buf.Length - 10) {
        this.impl_.WriteBytes(buf.Slice(0, pos));
        pos = 0;
      }
      pos += EncodeULeb128_(value, buf.Slice(pos));
    }
    if (pos > 0) {
      this.impl_.WriteBytes(buf.Slice(0, pos));
    }
  }


  public void WriteSLeb128(long value) {
#if NET8_0_OR_GREATER
    if (this.impl_.TryGetWriteSpan(10, out var direct)) {
      this.impl_.AdvanceWriteSpan(EncodeSLeb128_(value, direct));
      return;
    }
#endif
    Span<byte> buf = stackalloc byte[10];
    var len = EncodeSLeb128_(value, buf);
    this.impl_.WriteBytes(buf.Slice(0, len));
  }

  public void WriteSLeb128s(ReadOnlySpan<long> values) {
    if (values.IsEmpty) {
      return;
    }
    Span<byte> buf = stackalloc byte[256];
    var pos = 0;
    foreach (var value in values) {
      if (pos > buf.Length - 10) {
        this.impl_.WriteBytes(buf.Slice(0, pos));
        pos = 0;
      }
      pos += EncodeSLeb128_(value, buf.Slice(pos));
    }
    if (pos > 0) {
      this.impl_.WriteBytes(buf.Slice(0, pos));
    }
  }


  public void WriteVlq(ulong value) {
    Span<byte> buffer = stackalloc byte[10];
    var idx = EncodeVlq_(value, buffer);
    this.impl_.WriteBytes(buffer.Slice(idx));
  }

  public void WriteVlqs(ReadOnlySpan<ulong> values) {
    if (values.IsEmpty) {
      return;
    }
    Span<byte> buf = stackalloc byte[256];
    Span<byte> tmp = stackalloc byte[10];
    var pos = 0;
    foreach (var value in values) {
      var idx = EncodeVlq_(value, tmp);
      var len = 10 - idx;
      if (pos + len > buf.Length) {
        this.impl_.WriteBytes(buf.Slice(0, pos));
        pos = 0;
      }
      tmp.Slice(idx).CopyTo(buf.Slice(pos));
      pos += len;
    }
    if (pos > 0) {
      this.impl_.WriteBytes(buf.Slice(0, pos));
    }
  }


  public void WriteZigZag32(int value)
    => this.WriteULeb128(unchecked((uint) ((value << 1) ^ (value >> 31))));

  public void WriteZigZag32s(ReadOnlySpan<int> values) {
    if (values.IsEmpty) {
      return;
    }
    Span<byte> buf = stackalloc byte[256];
    var pos = 0;
    foreach (var value in values) {
      if (pos > buf.Length - 10) {
        this.impl_.WriteBytes(buf.Slice(0, pos));
        pos = 0;
      }
      var encoded = unchecked((uint) ((value << 1) ^ (value >> 31)));
      pos += EncodeULeb128_(encoded, buf.Slice(pos));
    }
    if (pos > 0) {
      this.impl_.WriteBytes(buf.Slice(0, pos));
    }
  }


  public void WriteZigZag64(long value)
    => this.WriteULeb128(unchecked((ulong) ((value << 1) ^ (value >> 63))));

  public void WriteZigZag64s(ReadOnlySpan<long> values) {
    if (values.IsEmpty) {
      return;
    }
    Span<byte> buf = stackalloc byte[256];
    var pos = 0;
    foreach (var value in values) {
      if (pos > buf.Length - 10) {
        this.impl_.WriteBytes(buf.Slice(0, pos));
        pos = 0;
      }
      var encoded = unchecked((ulong) ((value << 1) ^ (value >> 63)));
      pos += EncodeULeb128_(encoded, buf.Slice(pos));
    }
    if (pos > 0) {
      this.impl_.WriteBytes(buf.Slice(0, pos));
    }
  }


  public void WriteDecimal(decimal value) {
#if NET5_0_OR_GREATER
    Span<int> bits = stackalloc int[4];
    decimal.GetBits(value, bits);
    this.WriteInt32s(bits);
#else
    var bits = decimal.GetBits(value);
    this.WriteInt32s(bits);
#endif
  }

  public void WriteDecimals(ReadOnlySpan<decimal> values) {
    if (values.IsEmpty) {
      return;
    }
#if NET5_0_OR_GREATER
    Span<int> chunk = stackalloc int[64]; // 16 decimals
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(16, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        decimal.GetBits(values[offset + i], chunk.Slice(i * 4, 4));
      }
      this.WriteInt32s(chunk.Slice(0, batch * 4));
      offset += batch;
    }
#else
    foreach (var value in values) {
      this.WriteDecimal(value);
    }
#endif
  }

  public void WriteFixedPoint(
      float value,
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType)
    => this.WriteFixedPointCore_(value, signBits, integerBits, fractionBits, integerType);

  public void WriteFixedPoint(
      double value,
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType)
    => this.WriteFixedPointCore_(value, signBits, integerBits, fractionBits, integerType);

  private void WriteFixedPointCore_(
      double value,
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType) {
    var raw64 = BitLogic.ConvertDoubleToFixedPoint64(
        value, signBits, integerBits, fractionBits);
    switch (integerType) {
      case IntegerType.Byte:
        this.WriteByte((byte) raw64);
        break;
      case IntegerType.SByte:
        this.WriteSByte(unchecked((sbyte) raw64));
        break;
      case IntegerType.Int16:
        this.WriteInt16(unchecked((short) raw64));
        break;
      case IntegerType.UInt16:
        this.WriteUInt16((ushort) raw64);
        break;
      case IntegerType.Int24:
        this.WriteInt24(unchecked((int) raw64));
        break;
      case IntegerType.UInt24:
        this.WriteUInt24((uint) raw64);
        break;
      case IntegerType.Int32:
        this.WriteInt32(unchecked((int) raw64));
        break;
      case IntegerType.UInt32:
        this.WriteUInt32((uint) raw64);
        break;
      case IntegerType.Int64:
        this.WriteInt64(unchecked((long) raw64));
        break;
      case IntegerType.UInt64:
        this.WriteUInt64(raw64);
        break;
      case IntegerType.ULeb128:
        this.WriteULeb128(raw64);
        break;
      case IntegerType.SLeb128:
        this.WriteSLeb128(unchecked((long) raw64));
        break;
      case IntegerType.Vlq:
        this.WriteVlq(raw64);
        break;
      case IntegerType.ZigZag32:
        this.WriteZigZag32(unchecked((int) raw64));
        break;
      case IntegerType.ZigZag64:
        this.WriteZigZag64(unchecked((long) raw64));
        break;
      default:
        throw new ArgumentOutOfRangeException(nameof(integerType), integerType, null);
    }
  }
}