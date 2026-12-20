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
#if NET8_0_OR_GREATER
    var span = System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpan(
        ref Unsafe.As<T, float>(ref Unsafe.AsRef(in value)),
        Unsafe.SizeOf<T>() / sizeof(float));
    bw.WriteSingles(span);
#else
    fixed (T* ptr = &value) {
      var span = new Span<T>(ptr, 1);
      bw.WriteSingles(span.Cast<T, float>());
    }
#endif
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

    bw.WriteSingle(value.X, format);
    bw.WriteSingle(value.Y, format);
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

    bw.WriteSingle(value.X, format);
    bw.WriteSingle(value.Y, format);
    bw.WriteSingle(value.Z, format);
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

    bw.WriteSingle(value.X, format);
    bw.WriteSingle(value.Y, format);
    bw.WriteSingle(value.Z, format);
    bw.WriteSingle(value.W, format);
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

    bw.WriteSingle(value.X, format);
    bw.WriteSingle(value.Y, format);
    bw.WriteSingle(value.Z, format);
    bw.WriteSingle(value.W, format);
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

#if NET8_0_OR_GREATER
    const int batchCount = 8;
    Span<byte> buf = stackalloc byte[16 * batchCount];
    var isBigEndian = bw.Endianness == Endianness.BigEndian;
    var offset = 0;
    while (offset < values.Length) {
      var n = Math.Min(batchCount, values.Length - offset);
      for (var i = 0; i < n; ++i) {
        values[offset + i].TryWriteBytes(buf.Slice(i * 16, 16), isBigEndian, out _);
      }
      bw.WriteBytes(buf.Slice(0, n * 16));
      offset += n;
    }
#else
    foreach (var value in values) {
      bw.WriteGuid(value);
    }
#endif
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

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteSystemHalves(this IBinaryWriter bw, ReadOnlySpan<System.Half> values)
    => bw.WriteUInt16s(System.Runtime.InteropServices.MemoryMarshal.Cast<System.Half, ushort>(values));
#endif


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteUnmanagedStructs<T>(
      this IBinaryWriter bw,
      ReadOnlySpan<T> src,
      int componentStride)
      where T : unmanaged {
    if (src.IsEmpty) {
      return;
    }

    var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(src);
    if (componentStride <= 1) {
      bw.WriteBytes(bytes);
    } else {
      bw.WriteBytesAndFlip(bytes, componentStride);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteFixedEndianUnmanagedStructs<T>(
      this IBinaryWriter bw,
      ReadOnlySpan<T> src,
      int componentStride,
      Endianness fixedEndianness)
      where T : unmanaged {
    if (src.IsEmpty) {
      return;
    }

    var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(src);
    if (componentStride <= 1 ||
        fixedEndianness == (BitConverter.IsLittleEndian ? Endianness.LittleEndian : Endianness.BigEndian)) {
      bw.WriteBytes(bytes);
    } else if (bw is SchemaBinaryWriter sbw) {
      sbw.WriteBytesAndFlipUnconditional(bytes, componentStride);
    } else {
      var pushed = bw.Endianness != fixedEndianness;
      if (pushed) {
        bw.PushMemberEndianness(fixedEndianness);
      }
      try {
        bw.WriteBytesAndFlip(bytes, componentStride);
      } finally {
        if (pushed) {
          bw.PopEndianness();
        }
      }
    }
  }

#if NET7_0_OR_GREATER
  public static void WriteUInt128(this IBinaryWriter bw, UInt128 value) {
#if NET8_0_OR_GREATER
    Span<byte> raw = stackalloc byte[16];
    if (bw.Endianness == Endianness.BigEndian) {
      System.Buffers.Binary.BinaryPrimitives.WriteUInt128BigEndian(raw, value);
    } else {
      System.Buffers.Binary.BinaryPrimitives.WriteUInt128LittleEndian(raw, value);
    }
    bw.WriteBytes(raw);
#else
    if (bw.Endianness == Endianness.BigEndian) {
      bw.WriteUInt64((ulong) (value >> 64));
      bw.WriteUInt64((ulong) value);
    } else {
      bw.WriteUInt64((ulong) value);
      bw.WriteUInt64((ulong) (value >> 64));
    }
#endif
  }

  public static void WriteUInt128s(this IBinaryWriter bw, ReadOnlySpan<UInt128> values) {
    if (values.IsEmpty) {
      return;
    }
#if NET8_0_OR_GREATER
    if (BitConverter.IsLittleEndian && bw.Endianness == Endianness.LittleEndian) {
      bw.WriteBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(values));
      return;
    }

    const int batchCount = 16;
    Span<byte> buf = stackalloc byte[16 * batchCount];
    var isBigEndian = bw.Endianness == Endianness.BigEndian;
    var offset = 0;
    while (offset < values.Length) {
      var n = Math.Min(batchCount, values.Length - offset);
      for (var i = 0; i < n; ++i) {
        var elem = buf.Slice(i * 16, 16);
        if (isBigEndian) {
          System.Buffers.Binary.BinaryPrimitives.WriteUInt128BigEndian(elem, values[offset + i]);
        } else {
          System.Buffers.Binary.BinaryPrimitives.WriteUInt128LittleEndian(elem, values[offset + i]);
        }
      }
      bw.WriteBytes(buf.Slice(0, n * 16));
      offset += n;
    }
#else
    foreach (var value in values) {
      bw.WriteUInt128(value);
    }
#endif
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteInt128(this IBinaryWriter bw, Int128 value)
    => bw.WriteUInt128(unchecked((UInt128) value));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteInt128s(this IBinaryWriter bw, ReadOnlySpan<Int128> values)
    => bw.WriteUInt128s(System.Runtime.InteropServices.MemoryMarshal.Cast<Int128, UInt128>(values));
#endif
}