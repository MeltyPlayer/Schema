using System;
using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  private const int MAX_SPECIAL_CHUNK_COUNT_ = 128;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertInt24(int expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt24());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int ReadInt24() {
    this.AssertCanReadBytes_(3);
    Span<byte> buffer = stackalloc byte[3];
    this.bufferedStream_.FillBuffer(buffer, 3);
    return SchemaBinaryReader.ConvertInt24_(buffer, 0);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int[] ReadInt24s(long count) {
    this.AssertCanReadElements_(count, 3);
    var newArray = new int[count];
    this.ReadInt24s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadInt24s(Span<int> dst) {
    const int size = 3;
    this.FillBuffer_(checked((long) size * dst.Length), size);
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] =
          SchemaBinaryReader.ConvertInt24_(this.bufferedStream_.Buffer, i);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUInt24(uint expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt24());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint ReadUInt24() {
    this.AssertCanReadBytes_(3);
    Span<byte> buffer = stackalloc byte[3];
    this.bufferedStream_.FillBuffer(buffer, 3);
    return SchemaBinaryReader.ConvertUInt24_(buffer, 0);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint[] ReadUInt24s(long count) {
    this.AssertCanReadElements_(count, 3);
    var newArray = new uint[count];
    this.ReadUInt24s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUInt24s(Span<uint> dst) {
    const int size = 3;
    this.FillBuffer_(checked((long) size * dst.Length), size);
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] =
          SchemaBinaryReader.ConvertUInt24_(this.bufferedStream_.Buffer, i);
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
    var newArray = new float[count];
    this.ReadHalves(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadHalves(Span<float> dst) {
    Span<ushort> values =
        stackalloc ushort[Math.Min(dst.Length, MAX_SPECIAL_CHUNK_COUNT_)];
    for (var offset = 0; offset < dst.Length; offset += values.Length) {
      var chunkLen = Math.Min(values.Length, dst.Length - offset);
      var chunk = values.Slice(0, chunkLen);
      this.ReadUInt16s(chunk);
      for (var i = 0; i < chunkLen; ++i) {
        dst[offset + i] = SchemaBinaryReader.ConvertHalf_(chunk[i]);
      }
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSn8(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadSn8());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadSn8() {
    this.FillBuffer_(sizeof(byte));
    return SchemaBinaryReader.ConvertSn8_(this.bufferedStream_.Buffer, 0);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadSn8s(long count) {
    this.AssertCanReadElements_(count, sizeof(byte));
    var newArray = new float[count];
    this.ReadSn8s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSn8s(Span<float> dst) {
    const int size = sizeof(byte);
    this.FillBuffer_(size * dst.Length, size);
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] =
          SchemaBinaryReader.ConvertSn8_(this.bufferedStream_.Buffer, i);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUn8(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadUn8());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadUn8() {
    this.FillBuffer_(sizeof(byte));
    return SchemaBinaryReader.ConvertUn8_(this.bufferedStream_.Buffer, 0);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadUn8s(long count) {
    this.AssertCanReadElements_(count, sizeof(byte));
    var newArray = new float[count];
    this.ReadUn8s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUn8s(Span<float> dst) {
    const int size = sizeof(byte);
    this.FillBuffer_(size * dst.Length, size);
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] =
          SchemaBinaryReader.ConvertUn8_(this.bufferedStream_.Buffer, i);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSn16(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadSn16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadSn16()
    => SchemaBinaryReader.ConvertSn16_(this.ReadInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadSn16s(long count) {
    this.AssertCanReadElements_(count, sizeof(short));
    var newArray = new float[count];
    this.ReadSn16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSn16s(Span<float> dst) {
    Span<short> values =
        stackalloc short[Math.Min(dst.Length, MAX_SPECIAL_CHUNK_COUNT_)];
    for (var offset = 0; offset < dst.Length; offset += values.Length) {
      var chunkLen = Math.Min(values.Length, dst.Length - offset);
      var chunk = values.Slice(0, chunkLen);
      this.ReadInt16s(chunk);
      for (var i = 0; i < chunkLen; ++i) {
        dst[offset + i] = SchemaBinaryReader.ConvertSn16_(chunk[i]);
      }
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUn16(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadUn16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadUn16()
    => SchemaBinaryReader.ConvertUn16_(this.ReadUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadUn16s(long count) {
    this.AssertCanReadElements_(count, sizeof(ushort));
    var newArray = new float[count];
    this.ReadUn16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUn16s(Span<float> dst) {
    Span<ushort> values =
        stackalloc ushort[Math.Min(dst.Length, MAX_SPECIAL_CHUNK_COUNT_)];
    for (var offset = 0; offset < dst.Length; offset += values.Length) {
      var chunkLen = Math.Min(values.Length, dst.Length - offset);
      var chunk = values.Slice(0, chunkLen);
      this.ReadUInt16s(chunk);
      for (var i = 0; i < chunkLen; ++i) {
        dst[offset + i] = SchemaBinaryReader.ConvertUn16_(chunk[i]);
      }
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertULeb128(ulong expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadULeb128());

  public ulong ReadULeb128() {
    ulong result = 0;
    var shift = 0;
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
    var array = new ulong[count];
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
    byte b;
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
    var array = new long[count];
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
    var array = new ulong[count];
    this.ReadVlqs(array);
    return array;
  }

  public void ReadVlqs(Span<ulong> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadVlq();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertDecimal(decimal expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadDecimal());

  public decimal ReadDecimal() {
    Span<int> bits = stackalloc int[4];
    this.ReadInt32s(bits);
    return new decimal([bits[0], bits[1], bits[2], bits[3]]);
  }

  public decimal[] ReadDecimals(long count) {
    this.AssertCanReadElements_(count, 16);
    var array = new decimal[count];
    this.ReadDecimals(array);
    return array;
  }

  public void ReadDecimals(Span<decimal> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadDecimal();
    }
  }
}