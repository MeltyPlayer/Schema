using System;
using System.Numerics;
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;

namespace schema.binary;

public static partial class BinaryWriterExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static unsafe void WriteFloatArrayStruct_<T>(
      this IBinaryWriter bw,
      in T value)
      where T : unmanaged {
    fixed (T* ptr = &value) {
      var span = new Span<T>(ptr, 1);
      bw.WriteSingles(span.Cast<T, float>());
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static void WriteFloatArrayStructs_<T>(this IBinaryWriter bw,
                                                 ReadOnlySpan<T> dst)
      where T : unmanaged
    => bw.WriteSingles(dst.Cast<T, float>());


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteVector2(this IBinaryWriter bw, in Vector2 value)
    => bw.WriteFloatArrayStruct_(value);

  public static void WriteVector2(this IBinaryWriter bw, in Vector2 value, NumberType format) {
    if (format == NumberType.Single) {
      bw.WriteVector2(value);
      return;
    }

    bw.WriteSingleAsNumber_(value.X, format);
    bw.WriteSingleAsNumber_(value.Y, format);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteVector2s(this IBinaryWriter bw,
                                   ReadOnlySpan<Vector2> values)
    => bw.WriteFloatArrayStructs_(values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteVector2s(this IBinaryWriter bw,
                                   ReadOnlySpan<Vector2> values,
                                   NumberType format)
    => bw.WriteSingles(values.Cast<Vector2, float>(), format);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteVector3(this IBinaryWriter bw, in Vector3 value)
    => bw.WriteFloatArrayStruct_(value);

  public static void WriteVector3(this IBinaryWriter bw, in Vector3 value, NumberType format) {
    if (format == NumberType.Single) {
      bw.WriteVector3(value);
      return;
    }

    bw.WriteSingleAsNumber_(value.X, format);
    bw.WriteSingleAsNumber_(value.Y, format);
    bw.WriteSingleAsNumber_(value.Z, format);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteVector3s(this IBinaryWriter bw,
                                   ReadOnlySpan<Vector3> values)
    => bw.WriteFloatArrayStructs_(values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteVector3s(this IBinaryWriter bw,
                                   ReadOnlySpan<Vector3> values,
                                   NumberType format)
    => bw.WriteSingles(values.Cast<Vector3, float>(), format);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteVector4(this IBinaryWriter bw, in Vector4 value)
    => bw.WriteFloatArrayStruct_(value);

  public static void WriteVector4(this IBinaryWriter bw, in Vector4 value, NumberType format) {
    if (format == NumberType.Single) {
      bw.WriteVector4(value);
      return;
    }

    bw.WriteSingleAsNumber_(value.X, format);
    bw.WriteSingleAsNumber_(value.Y, format);
    bw.WriteSingleAsNumber_(value.Z, format);
    bw.WriteSingleAsNumber_(value.W, format);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteVector4s(this IBinaryWriter bw,
                                   ReadOnlySpan<Vector4> values)
    => bw.WriteFloatArrayStructs_(values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteVector4s(this IBinaryWriter bw,
                                   ReadOnlySpan<Vector4> values,
                                   NumberType format)
    => bw.WriteSingles(values.Cast<Vector4, float>(), format);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteMatrix3x2(this IBinaryWriter bw, in Matrix3x2 value)
    => bw.WriteFloatArrayStruct_(value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteMatrix3x2s(this IBinaryWriter bw,
                                     ReadOnlySpan<Matrix3x2> values)
    => bw.WriteFloatArrayStructs_(values);

  public static void WriteMatrix3x2sTransposed(this IBinaryWriter bw,
                                               ReadOnlySpan<Matrix3x2> values) {
    if (values.IsEmpty) {
      return;
    }

    Span<float> scratch = stackalloc float[192]; // 32 * 6
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(32, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        var v = values[offset + i];
        var b = i * 6;
        scratch[b] = v.M11;
        scratch[b + 1] = v.M21;
        scratch[b + 2] = v.M31;
        scratch[b + 3] = v.M12;
        scratch[b + 4] = v.M22;
        scratch[b + 5] = v.M32;
      }
      bw.WriteSingles(scratch.Slice(0, batch * 6));
      offset += batch;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteMatrix4x4(this IBinaryWriter bw, in Matrix4x4 value)
    => bw.WriteFloatArrayStruct_(value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteMatrix4x4s(this IBinaryWriter bw,
                                     ReadOnlySpan<Matrix4x4> values)
    => bw.WriteFloatArrayStructs_(values);

  public static void WriteMatrix4x4sTransposed(this IBinaryWriter bw,
                                               ReadOnlySpan<Matrix4x4> values) {
    if (values.IsEmpty) {
      return;
    }

    Span<Matrix4x4> scratch = stackalloc Matrix4x4[16];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(scratch.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        scratch[i] = Matrix4x4.Transpose(values[offset + i]);
      }
      bw.WriteMatrix4x4s(scratch.Slice(0, batch));
      offset += batch;
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteQuaternion(this IBinaryWriter bw, in Quaternion value)
    => bw.WriteFloatArrayStruct_(value);

  public static void WriteQuaternion(this IBinaryWriter bw, in Quaternion value, NumberType format) {
    if (format == NumberType.Single) {
      bw.WriteQuaternion(value);
      return;
    }

    bw.WriteSingleAsNumber_(value.X, format);
    bw.WriteSingleAsNumber_(value.Y, format);
    bw.WriteSingleAsNumber_(value.Z, format);
    bw.WriteSingleAsNumber_(value.W, format);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static void WriteSingleAsNumber_(this IBinaryWriter bw, float value, NumberType format) {
    switch (format) {
      case NumberType.SByte:   bw.WriteSByte((sbyte) value); break;
      case NumberType.Byte:    bw.WriteByte((byte) value); break;
      case NumberType.Int16:   bw.WriteInt16((short) value); break;
      case NumberType.UInt16:  bw.WriteUInt16((ushort) value); break;
      case NumberType.Int24:   bw.WriteInt24((int) value); break;
      case NumberType.UInt24:  bw.WriteUInt24((uint) value); break;
      case NumberType.Int32:   bw.WriteInt32((int) value); break;
      case NumberType.UInt32:  bw.WriteUInt32((uint) value); break;
      case NumberType.Int64:   bw.WriteInt64((long) value); break;
      case NumberType.UInt64:  bw.WriteUInt64((ulong) value); break;
      case NumberType.Half:    bw.WriteHalf(value); break;
      case NumberType.Single:  bw.WriteSingle(value); break;
      case NumberType.Double:  bw.WriteDouble(value); break;
      case NumberType.SNorm8:  bw.WriteSNorm8(value); break;
      case NumberType.UNorm8:  bw.WriteUNorm8(value); break;
      case NumberType.SNorm16: bw.WriteSNorm16(value); break;
      case NumberType.UNorm16: bw.WriteUNorm16(value); break;
      default:
        throw new ArgumentOutOfRangeException(nameof(format), format, null);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteQuaternions(this IBinaryWriter bw,
                                      ReadOnlySpan<Quaternion> values)
    => bw.WriteFloatArrayStructs_(values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteQuaternions(this IBinaryWriter bw,
                                      ReadOnlySpan<Quaternion> values,
                                      NumberType format)
    => bw.WriteSingles(values.Cast<Quaternion, float>(), format);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteGuid(this IBinaryWriter bw, in Guid value) {
#if NET8_0_OR_GREATER
    Span<byte> bytes = stackalloc byte[16];
    value.TryWriteBytes(bytes, bigEndian: bw.Endianness == Endianness.BigEndian, out _);
    bw.WriteBytes(bytes);
#else
    var bytes = value.ToByteArray();
    if (bw.Endianness == Endianness.BigEndian) {
      SwapBytes_(bytes, 0, 3);
      SwapBytes_(bytes, 1, 2);
      SwapBytes_(bytes, 4, 5);
      SwapBytes_(bytes, 6, 7);
    }
    bw.WriteBytes(bytes);
#endif
  }

  public static void WriteGuids(this IBinaryWriter bw, ReadOnlySpan<Guid> values) {
    if (BitConverter.IsLittleEndian && bw.Endianness == Endianness.LittleEndian) {
      bw.WriteBytes(values.Cast<Guid, byte>());
      return;
    }

    foreach (var value in values) {
      bw.WriteGuid(value);
    }
  }

#if !NET8_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static void SwapBytes_(byte[] bytes, int a, int b)
    => (bytes[a], bytes[b]) = (bytes[b], bytes[a]);
#endif


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteMatrix3x2Transposed(this IBinaryWriter bw, in Matrix3x2 value) {
    Span<float> f = [value.M11, value.M21, value.M31, value.M12, value.M22, value.M32];
    bw.WriteSingles(f);
  }


#if NET5_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteSystemHalf(this IBinaryWriter bw, System.Half value)
    => bw.WriteUInt16(BitConverter.HalfToUInt16Bits(value));

  public static void WriteSystemHalves(this IBinaryWriter bw, ReadOnlySpan<System.Half> values) {
    foreach (var value in values) {
      bw.WriteSystemHalf(value);
    }
  }
#endif


#if NET7_0_OR_GREATER
  public static void WriteUInt128(this IBinaryWriter bw, UInt128 value) {
    if (bw.Endianness == Endianness.BigEndian) {
      bw.WriteUInt64((ulong) (value >> 64));
      bw.WriteUInt64((ulong) value);
    } else {
      bw.WriteUInt64((ulong) value);
      bw.WriteUInt64((ulong) (value >> 64));
    }
  }

  public static void WriteUInt128s(this IBinaryWriter bw, ReadOnlySpan<UInt128> values) {
    foreach (var value in values) {
      bw.WriteUInt128(value);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteInt128(this IBinaryWriter bw, Int128 value)
    => bw.WriteUInt128(unchecked((UInt128) value));

  public static void WriteInt128s(this IBinaryWriter bw, ReadOnlySpan<Int128> values) {
    foreach (var value in values) {
      bw.WriteInt128(value);
    }
  }
#endif
}