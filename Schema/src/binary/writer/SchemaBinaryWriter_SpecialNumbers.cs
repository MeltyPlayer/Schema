using System;
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt24(int value)
    => this.WriteUInt24((uint) value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt24s(ReadOnlySpan<int> values) {
    Span<byte> bytes = stackalloc byte[3];
    var isLittleEndian = this.Endianness == Endianness.LittleEndian;
    foreach (var value in values) {
      WriteInt24Bytes_((uint) value, isLittleEndian, bytes);
      this.impl_.WriteBytes(bytes);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt24(uint value) {
    Span<byte> bytes = stackalloc byte[3];
    WriteInt24Bytes_(value, this.Endianness == Endianness.LittleEndian, bytes);
    this.impl_.WriteBytes(bytes);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt24s(ReadOnlySpan<uint> values) {
    Span<byte> bytes = stackalloc byte[3];
    var isLittleEndian = this.Endianness == Endianness.LittleEndian;
    foreach (var value in values) {
      WriteInt24Bytes_(value, isLittleEndian, bytes);
      this.impl_.WriteBytes(bytes);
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
  public unsafe void WriteHalf(float value) {
    var ptr = &value;
    this.WriteHalves(new Span<float>(ptr, 1));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteHalves(ReadOnlySpan<float> values) {
    foreach (var value in values) {
#if NET6_0_OR_GREATER
      var half = (Half) value;
#else
      var half = new Half(value);
#endif
      this.impl_.WriteAndFlip(half);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUn8(float value) {
    var clamped = Math.Min(Math.Max(value, 0f), 1f);
    var un8 = (byte) Math.Round(clamped * 255f);
    this.WriteByte(un8);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUn8s(ReadOnlySpan<float> values) {
    foreach (var value in values) {
      this.WriteUn8(value);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSn8(float value) {
    var clamped = Math.Min(Math.Max(value, -1f), 1f);
    var sn8 = (byte) (sbyte) Math.Round(clamped * 127f);
    this.WriteByte(sn8);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSn8s(ReadOnlySpan<float> values) {
    foreach (var value in values) {
      this.WriteSn8(value);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUn16(float value) {
    var clamped = Math.Min(Math.Max(value, 0f), 1f);
    var un16 = (ushort) Math.Round(clamped * 65535f);
    this.WriteUInt16(un16);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUn16s(ReadOnlySpan<float> values) {
    foreach (var value in values) {
      this.WriteUn16(value);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSn16(float value) {
    var clamped = Math.Min(Math.Max(value, -1f), 1f);
    var sn16 = (short) Math.Round(clamped * 32767f);
    this.WriteInt16(sn16);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSn16s(ReadOnlySpan<float> values) {
    foreach (var value in values) {
      this.WriteSn16(value);
    }
  }


  public void WriteULeb128(ulong value) {
    do {
      var b = (byte) (value & 0x7F);
      value >>= 7;
      if (value != 0) {
        b |= 0x80;
      }
      this.WriteByte(b);
    } while (value != 0);
  }

  public void WriteULeb128s(ReadOnlySpan<ulong> values) {
    foreach (var value in values) {
      this.WriteULeb128(value);
    }
  }


  public void WriteSLeb128(long value) {
    while (true) {
      var b = (byte) (value & 0x7F);
      value >>= 7;
      var signBitSet = (b & 0x40) != 0;
      if ((value == 0 && !signBitSet) || (value == -1 && signBitSet)) {
        this.WriteByte(b);
        return;
      }

      this.WriteByte((byte) (b | 0x80));
    }
  }

  public void WriteSLeb128s(ReadOnlySpan<long> values) {
    foreach (var value in values) {
      this.WriteSLeb128(value);
    }
  }


  public void WriteVlq(ulong value) {
    Span<byte> buffer = stackalloc byte[10];
    var idx = buffer.Length - 1;
    buffer[idx] = (byte) (value & 0x7F);
    value >>= 7;
    while (value != 0) {
      buffer[--idx] = (byte) ((value & 0x7F) | 0x80);
      value >>= 7;
    }

    this.WriteBytes(buffer.Slice(idx));
  }

  public void WriteVlqs(ReadOnlySpan<ulong> values) {
    foreach (var value in values) {
      this.WriteVlq(value);
    }
  }


  public void WriteDecimal(decimal value) {
    var bits = decimal.GetBits(value);
    this.WriteInt32s(bits);
  }

  public void WriteDecimals(ReadOnlySpan<decimal> values) {
    foreach (var value in values) {
      this.WriteDecimal(value);
    }
  }
}