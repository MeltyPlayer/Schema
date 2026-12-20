using System;
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;

using schema.util;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static T[] AllocateUninitializedArray_<T>(int count)
      where T : unmanaged
#if NET5_0_OR_GREATER
    => count == 0 ? Array.Empty<T>() : GC.AllocateUninitializedArray<T>(count);
#else
    => count == 0 ? Array.Empty<T>() : new T[count];
#endif

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertInt24(int expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt24());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int ReadInt24() {
    var pos = this.windowPos_;
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    if (this.windowAvailableEnd_ - pos >= 3) {
      this.windowPos_ = pos + 3;
      var span = new ReadOnlySpan<byte>(this.windowArray_, pos, 3);
      return SchemaBinaryReader.ConvertInt24_(span, 0, isBigEndian);
    }

    return this.ReadInt24Slow_(isBigEndian);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private int ReadInt24Slow_(bool isBigEndian) {
    Span<byte> buffer = stackalloc byte[3];
    this.ReadBytesSlow_(buffer);
    return SchemaBinaryReader.ConvertInt24_(buffer, 0, isBigEndian);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int[] ReadInt24s(long count) {
    this.AssertCanReadElements_(count, 3);
    var newArray = AllocateUninitializedArray_<int>(checked((int) count));
    this.ReadInt24s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadInt24s(Span<int> dst) {
    if (dst.IsEmpty) {
      return;
    }

    // Store raw 3-byte records at the tail [dst.Length .. 4*dst.Length) and decode
    // forward; write offset (4*i) always trails read offset (dst.Length + 3*i).
    var rawBytes = dst.AsBytes().Slice(dst.Length);
    this.ReadBytes(rawBytes);
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = SchemaBinaryReader.ConvertInt24_(rawBytes, i, isBigEndian);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUInt24(uint expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt24());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint ReadUInt24() {
    var pos = this.windowPos_;
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    if (this.windowAvailableEnd_ - pos >= 3) {
      this.windowPos_ = pos + 3;
      var span = new ReadOnlySpan<byte>(this.windowArray_, pos, 3);
      return SchemaBinaryReader.ConvertUInt24_(span, 0, isBigEndian);
    }

    return this.ReadUInt24Slow_(isBigEndian);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private uint ReadUInt24Slow_(bool isBigEndian) {
    Span<byte> buffer = stackalloc byte[3];
    this.ReadBytesSlow_(buffer);
    return SchemaBinaryReader.ConvertUInt24_(buffer, 0, isBigEndian);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint[] ReadUInt24s(long count) {
    this.AssertCanReadElements_(count, 3);
    var newArray = AllocateUninitializedArray_<uint>(checked((int) count));
    this.ReadUInt24s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUInt24s(Span<uint> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var rawBytes = dst.AsBytes().Slice(dst.Length);
    this.ReadBytes(rawBytes);
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = SchemaBinaryReader.ConvertUInt24_(rawBytes, i, isBigEndian);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertHalf(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadHalf());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadHalf()
    => SchemaBinaryReader.ConvertHalf_(this.ReadUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadHalves(long count) {
    this.AssertCanReadElements_(count, sizeof(ushort));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadHalves(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadHalves(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var shorts = dst.Cast<float, ushort>().Slice(dst.Length);
    this.ReadUInt16s(shorts);
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = SchemaBinaryReader.ConvertHalf_(shorts[i]);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSNorm8(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadSNorm8());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadSNorm8() => SchemaBinaryReader.ConvertSn8_(this.ReadByte());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadSNorm8s(long count) {
    this.AssertCanReadElements_(count, sizeof(byte));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadSNorm8s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSNorm8s(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var bytes = dst.AsBytes().Slice(dst.Length * 3);
    this.ReadBytes(bytes);
    var lut = SN8_LUT_;
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = lut[bytes[i]];
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUNorm8(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadUNorm8());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadUNorm8() => SchemaBinaryReader.ConvertUn8_(this.ReadByte());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadUNorm8s(long count) {
    this.AssertCanReadElements_(count, sizeof(byte));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadUNorm8s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUNorm8s(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var bytes = dst.AsBytes().Slice(dst.Length * 3);
    this.ReadBytes(bytes);
    var lut = UN8_LUT_;
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = lut[bytes[i]];
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSNorm16(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadSNorm16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadSNorm16()
    => SchemaBinaryReader.ConvertSn16_(this.ReadInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadSNorm16s(long count) {
    this.AssertCanReadElements_(count, sizeof(short));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadSNorm16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSNorm16s(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var shorts = dst.Cast<float, short>().Slice(dst.Length);
    this.ReadInt16s(shorts);
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = SchemaBinaryReader.ConvertSn16_(shorts[i]);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUNorm16(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadUNorm16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadUNorm16()
    => SchemaBinaryReader.ConvertUn16_(this.ReadUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadUNorm16s(long count) {
    this.AssertCanReadElements_(count, sizeof(ushort));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadUNorm16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUNorm16s(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var shorts = dst.Cast<float, ushort>().Slice(dst.Length);
    this.ReadUInt16s(shorts);
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = SchemaBinaryReader.ConvertUn16_(shorts[i]);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertULeb128(ulong expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadULeb128());

  public ulong ReadULeb128() {
    ulong result = 0;
    var shift = 0;
    var pos = this.windowPos_;
    var availEnd = this.windowAvailableEnd_;
    var bytes = this.windowArray_;
    while (pos < availEnd) {
      var b = bytes[pos++];
      if (shift >= 63 && b > 0x01) {
        this.windowPos_ = pos;
        throw new OverflowException("ULeb128 value exceeds 64-bit range.");
      }

      result |= ((ulong) (b & 0x7F)) << shift;
      if ((b & 0x80) == 0) {
        this.windowPos_ = pos;
        return result;
      }

      shift += 7;
    }

    this.windowPos_ = pos;
    if (this.hasDirectMemory_) {
      var directSpan = this.directMemory_.Span;
      var end = (int) Math.Min(
          (long) directSpan.Length,
          this.currentScopeEnd_ - this.windowBaseAbsPos_);
      while (pos < end) {
        var b = directSpan[pos++];
        if (shift >= 63 && b > 0x01) {
          this.windowPos_ = pos;
          throw new OverflowException("ULeb128 value exceeds 64-bit range.");
        }

        result |= ((ulong) (b & 0x7F)) << shift;
        if ((b & 0x80) == 0) {
          this.windowPos_ = pos;
          return result;
        }

        shift += 7;
      }

      this.windowPos_ = pos;
    }

    while (true) {
      var b = this.ReadByte();
      if (shift >= 63 && b > 0x01) {
        throw new OverflowException("ULeb128 value exceeds 64-bit range.");
      }

      result |= ((ulong) (b & 0x7F)) << shift;
      if ((b & 0x80) == 0) {
        return result;
      }

      shift += 7;
    }
  }

  public ulong[] ReadULeb128s(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<ulong>(checked((int) count));
    this.ReadULeb128s(array);
    return array;
  }

  public void ReadULeb128s(Span<ulong> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadULeb128();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSLeb128(long expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadSLeb128());

  public long ReadSLeb128() {
    long result = 0;
    var shift = 0;
    byte b = 0;
    var pos = this.windowPos_;
    var availEnd = this.windowAvailableEnd_;
    var bytes = this.windowArray_;
    while (pos < availEnd) {
      b = bytes[pos++];
      if (shift >= 63 && b != 0x00 && b != 0x7F) {
        this.windowPos_ = pos;
        throw new OverflowException("SLeb128 value exceeds 64-bit range.");
      }

      result |= ((long) (b & 0x7F)) << shift;
      shift += 7;
      if ((b & 0x80) == 0) {
        this.windowPos_ = pos;
        if (shift < 64 && (b & 0x40) != 0) {
          result |= -1L << shift;
        }
        return result;
      }
    }

    this.windowPos_ = pos;
    if (this.hasDirectMemory_) {
      var directSpan = this.directMemory_.Span;
      var end = (int) Math.Min(
          (long) directSpan.Length,
          this.currentScopeEnd_ - this.windowBaseAbsPos_);
      while (pos < end) {
        b = directSpan[pos++];
        if (shift >= 63 && b != 0x00 && b != 0x7F) {
          this.windowPos_ = pos;
          throw new OverflowException("SLeb128 value exceeds 64-bit range.");
        }

        result |= ((long) (b & 0x7F)) << shift;
        shift += 7;
        if ((b & 0x80) == 0) {
          this.windowPos_ = pos;
          if (shift < 64 && (b & 0x40) != 0) {
            result |= -1L << shift;
          }
          return result;
        }
      }

      this.windowPos_ = pos;
    }

    while (true) {
      b = this.ReadByte();
      if (shift >= 63 && b != 0x00 && b != 0x7F) {
        throw new OverflowException("SLeb128 value exceeds 64-bit range.");
      }

      result |= ((long) (b & 0x7F)) << shift;
      shift += 7;
      if ((b & 0x80) == 0) {
        break;
      }
    }

    if (shift < 64 && (b & 0x40) != 0) {
      result |= -1L << shift;
    }

    return result;
  }

  public long[] ReadSLeb128s(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<long>(checked((int) count));
    this.ReadSLeb128s(array);
    return array;
  }

  public void ReadSLeb128s(Span<long> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadSLeb128();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertVlq(ulong expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadVlq());

  public ulong ReadVlq() {
    ulong result = 0;
    var byteCount = 0;
    var pos = this.windowPos_;
    var availEnd = this.windowAvailableEnd_;
    var bytes = this.windowArray_;
    while (pos < availEnd) {
      var b = bytes[pos++];
      if (result > (ulong.MaxValue >> 7)) {
        this.windowPos_ = pos;
        throw new OverflowException("VLQ value exceeds 64-bit range.");
      }

      result = (result << 7) | (ulong) (b & 0x7F);
      if ((b & 0x80) == 0) {
        this.windowPos_ = pos;
        return result;
      }

      if (++byteCount >= 10) {
        this.windowPos_ = pos;
        throw new OverflowException("VLQ value exceeds 64-bit range.");
      }
    }

    this.windowPos_ = pos;
    if (this.hasDirectMemory_) {
      var directSpan = this.directMemory_.Span;
      var end = (int) Math.Min(
          (long) directSpan.Length,
          this.currentScopeEnd_ - this.windowBaseAbsPos_);
      while (pos < end) {
        var b = directSpan[pos++];
        if (result > (ulong.MaxValue >> 7)) {
          this.windowPos_ = pos;
          throw new OverflowException("VLQ value exceeds 64-bit range.");
        }

        result = (result << 7) | (ulong) (b & 0x7F);
        if ((b & 0x80) == 0) {
          this.windowPos_ = pos;
          return result;
        }

        if (++byteCount >= 10) {
          this.windowPos_ = pos;
          throw new OverflowException("VLQ value exceeds 64-bit range.");
        }
      }

      this.windowPos_ = pos;
    }

    while (true) {
      var b = this.ReadByte();
      if (result > (ulong.MaxValue >> 7)) {
        throw new OverflowException("VLQ value exceeds 64-bit range.");
      }

      result = (result << 7) | (ulong) (b & 0x7F);
      if ((b & 0x80) == 0) {
        return result;
      }

      if (++byteCount >= 10) {
        throw new OverflowException("VLQ value exceeds 64-bit range.");
      }
    }
  }

  public ulong[] ReadVlqs(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<ulong>(checked((int) count));
    this.ReadVlqs(array);
    return array;
  }

  public void ReadVlqs(Span<ulong> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadVlq();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertZigZag32(int expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadZigZag32());

  public int ReadZigZag32() {
    var raw = this.ReadULeb128();
    if (raw > uint.MaxValue) {
      throw new OverflowException("ZigZag32 value exceeds 32-bit range.");
    }

    var u = (uint) raw;
    return unchecked((int) ((u >> 1) ^ (uint) -(int) (u & 1u)));
  }

  public int[] ReadZigZag32s(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<int>(checked((int) count));
    this.ReadZigZag32s(array);
    return array;
  }

  public void ReadZigZag32s(Span<int> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadZigZag32();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertZigZag64(long expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadZigZag64());

  public long ReadZigZag64() {
    var u = this.ReadULeb128();
    return unchecked((long) ((u >> 1) ^ (ulong) (-(long) (u & 1UL))));
  }

  public long[] ReadZigZag64s(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<long>(checked((int) count));
    this.ReadZigZag64s(array);
    return array;
  }

  public void ReadZigZag64s(Span<long> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadZigZag64();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertDecimal(decimal expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadDecimal());

  public decimal ReadDecimal() {
    Span<int> bits = stackalloc int[4];
    this.ReadInt32s(bits);
#if NET5_0_OR_GREATER
    return new decimal(bits);
#else
    return new decimal(
        bits[0],
        bits[1],
        bits[2],
        (bits[3] & int.MinValue) != 0,
        (byte) ((bits[3] >> 16) & 0x7F));
#endif
  }

  public decimal[] ReadDecimals(long count) {
    this.AssertCanReadElements_(count, 16);
    var array = AllocateUninitializedArray_<decimal>(checked((int) count));
    this.ReadDecimals(array);
    return array;
  }

  public void ReadDecimals(Span<decimal> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadDecimal();
    }
  }

  public float ReadFixedPoint(
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType) {
    if (integerType is IntegerType.Int64 or IntegerType.UInt64 or IntegerType.SLeb128 or IntegerType.ZigZag64) {
      var raw64 = integerType switch {
          IntegerType.UInt64 => this.ReadUInt64(),
          IntegerType.SLeb128 => unchecked((ulong) this.ReadSLeb128()),
          IntegerType.ZigZag64 => unchecked((ulong) this.ReadZigZag64()),
          _ => unchecked((ulong) this.ReadInt64()),
      };
      return BitLogic.ConvertFixedPointToSingle(
          raw64, signBits, integerBits, fractionBits);
    }
    if (integerType is IntegerType.ULeb128 or IntegerType.Vlq) {
      var rawVar = integerType == IntegerType.ULeb128
          ? this.ReadULeb128()
          : this.ReadVlq();
      return BitLogic.ConvertFixedPointToSingle(
          rawVar, signBits, integerBits, fractionBits);
    }

    var raw32 = this.ReadFixedPointRaw32_(integerType);
    return BitLogic.ConvertFixedPointToSingle(
        raw32, signBits, integerBits, fractionBits);
  }

  public double ReadFixedPointDouble(
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType) {
    if (integerType is IntegerType.Int64 or IntegerType.UInt64 or IntegerType.SLeb128 or IntegerType.ZigZag64) {
      var raw64 = integerType switch {
          IntegerType.UInt64 => this.ReadUInt64(),
          IntegerType.SLeb128 => unchecked((ulong) this.ReadSLeb128()),
          IntegerType.ZigZag64 => unchecked((ulong) this.ReadZigZag64()),
          _ => unchecked((ulong) this.ReadInt64()),
      };
      return BitLogic.ConvertFixedPointToDouble(
          raw64, signBits, integerBits, fractionBits);
    }
    if (integerType is IntegerType.ULeb128 or IntegerType.Vlq) {
      var rawVar = integerType == IntegerType.ULeb128
          ? this.ReadULeb128()
          : this.ReadVlq();
      return BitLogic.ConvertFixedPointToDouble(
          rawVar, signBits, integerBits, fractionBits);
    }

    var raw32 = this.ReadFixedPointRaw32_(integerType);
    return BitLogic.ConvertFixedPointToDouble(
        raw32, signBits, integerBits, fractionBits);
  }

  private uint ReadFixedPointRaw32_(IntegerType integerType)
    => integerType switch {
        IntegerType.Byte => this.ReadByte(),
        IntegerType.SByte => unchecked((uint) this.ReadSByte()),
        IntegerType.Int16 => unchecked((uint) this.ReadInt16()),
        IntegerType.UInt16 => this.ReadUInt16(),
        IntegerType.Int24 => unchecked((uint) this.ReadInt24()),
        IntegerType.UInt24 => this.ReadUInt24(),
        IntegerType.Int32 => unchecked((uint) this.ReadInt32()),
        IntegerType.UInt32 => this.ReadUInt32(),
        IntegerType.ZigZag32 => unchecked((uint) this.ReadZigZag32()),
        _ => throw new ArgumentOutOfRangeException(nameof(integerType), integerType, null)
    };
}