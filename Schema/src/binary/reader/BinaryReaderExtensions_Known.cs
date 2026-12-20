using System;
using System.Numerics;
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;

using schema.util.sequences;

namespace schema.binary;

public static partial class BinaryReaderExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static unsafe T ReadFloatArrayStruct_<T>(this IBinaryReader br)
      where T : unmanaged {
    T value;

    T* ptr = &value;
    var span = new Span<T>(ptr, 1);
    br.ReadSingles(span.Cast<T, float>());

    return value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static void ReadFloatArrayStructs_<T>(this IBinaryReader br,
                                                Span<T> dst)
      where T : unmanaged
    => br.ReadSingles(dst.Cast<T, float>());


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertVector2(this IBinaryReader br, in Vector2 expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadVector2());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertVector2(this IBinaryReader br, in Vector2 expectedValue, NumberType format)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadVector2(format));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector2 ReadVector2(this IBinaryReader br)
    => br.ReadFloatArrayStruct_<Vector2>();

  private static T[] ReadFloatVectorsUntilEof_<T>(
      this IBinaryReader br,
      int componentCount,
      NumberType format)
      where T : unmanaged {
    if (br is not SchemaBinaryReader { IsUnboundedNonSeekableScope_: true } &&
        format.TryGetFixedByteSize_(out var componentByteSize)) {
      var count = (br.Length - br.Position) / (componentByteSize * componentCount);
      if (count <= 0) {
        return Array.Empty<T>();
      }
      var array = SequencesUtil.AllocateUninitializedArray<T>(checked((int) count));
      br.ReadSingles(array.AsSpan().Cast<T, float>(), format);
      return array;
    }

    var list = new System.Collections.Generic.List<float>();
    while (!br.Eof) {
      for (var i = 0; i < componentCount; ++i) {
        list.Add(br.ReadSingle(format));
      }
    }
    var vecCount = list.Count / componentCount;
    if (vecCount == 0) {
      return Array.Empty<T>();
    }
    var result = SequencesUtil.AllocateUninitializedArray<T>(vecCount);
    var dst = result.AsSpan().Cast<T, float>();
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = list[i];
    }
    return result;
  }

  public static Vector2 ReadVector2(this IBinaryReader br, NumberType format) {
    if (format == NumberType.Single) {
      return br.ReadVector2();
    }

    Span<float> f = stackalloc float[2];
    br.ReadSingles(f, format);
    return new Vector2(f[0], f[1]);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadVector2s(this IBinaryReader br, Span<Vector2> dst)
    => br.ReadFloatArrayStructs_(dst);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector2[] ReadVector2s(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 8);
    var array = SequencesUtil.AllocateUninitializedArray<Vector2>(checked((int) count));
    br.ReadVector2s(array);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadVector2s(this IBinaryReader br,
                                  Span<Vector2> dst,
                                  NumberType format)
    => br.ReadSingles(dst.Cast<Vector2, float>(), format);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector2[] ReadVector2s(this IBinaryReader br,
                                       long count,
                                       NumberType format) {
    if (format == NumberType.Single) {
      return br.ReadVector2s(count);
    }

    SchemaBinaryReader.AssertCanReadElements_(br, count, 2 * format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<Vector2>(checked((int) count));
    br.ReadVector2s(array, format);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector2[] ReadVector2sUntilEof(this IBinaryReader br, NumberType format)
    => br.ReadFloatVectorsUntilEof_<Vector2>(2, format);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertVector3(this IBinaryReader br, in Vector3 expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadVector3());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertVector3(this IBinaryReader br, in Vector3 expectedValue, NumberType format)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadVector3(format));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector3 ReadVector3(this IBinaryReader br)
    => br.ReadFloatArrayStruct_<Vector3>();

  public static Vector3 ReadVector3(this IBinaryReader br, NumberType format) {
    if (format == NumberType.Single) {
      return br.ReadVector3();
    }

    Span<float> f = stackalloc float[3];
    br.ReadSingles(f, format);
    return new Vector3(f[0], f[1], f[2]);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadVector3s(this IBinaryReader br, Span<Vector3> dst)
    => br.ReadFloatArrayStructs_(dst);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector3[] ReadVector3s(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 12);
    var array = SequencesUtil.AllocateUninitializedArray<Vector3>(checked((int) count));
    br.ReadVector3s(array);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadVector3s(this IBinaryReader br,
                                  Span<Vector3> dst,
                                  NumberType format)
    => br.ReadSingles(dst.Cast<Vector3, float>(), format);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector3[] ReadVector3s(this IBinaryReader br,
                                       long count,
                                       NumberType format) {
    if (format == NumberType.Single) {
      return br.ReadVector3s(count);
    }

    SchemaBinaryReader.AssertCanReadElements_(br, count, 3 * format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<Vector3>(checked((int) count));
    br.ReadVector3s(array, format);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector3[] ReadVector3sUntilEof(this IBinaryReader br, NumberType format)
    => br.ReadFloatVectorsUntilEof_<Vector3>(3, format);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertVector4(this IBinaryReader br, in Vector4 expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadVector4());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertVector4(this IBinaryReader br, in Vector4 expectedValue, NumberType format)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadVector4(format));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector4 ReadVector4(this IBinaryReader br)
    => br.ReadFloatArrayStruct_<Vector4>();

  public static Vector4 ReadVector4(this IBinaryReader br, NumberType format) {
    if (format == NumberType.Single) {
      return br.ReadVector4();
    }

    Span<float> f = stackalloc float[4];
    br.ReadSingles(f, format);
    return new Vector4(f[0], f[1], f[2], f[3]);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadVector4s(this IBinaryReader br, Span<Vector4> dst)
    => br.ReadFloatArrayStructs_(dst);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector4[] ReadVector4s(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 16);
    var array = SequencesUtil.AllocateUninitializedArray<Vector4>(checked((int) count));
    br.ReadVector4s(array);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadVector4s(this IBinaryReader br,
                                  Span<Vector4> dst,
                                  NumberType format)
    => br.ReadSingles(dst.Cast<Vector4, float>(), format);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector4[] ReadVector4s(this IBinaryReader br,
                                       long count,
                                       NumberType format) {
    if (format == NumberType.Single) {
      return br.ReadVector4s(count);
    }

    SchemaBinaryReader.AssertCanReadElements_(br, count, 4 * format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<Vector4>(checked((int) count));
    br.ReadVector4s(array, format);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Vector4[] ReadVector4sUntilEof(this IBinaryReader br, NumberType format)
    => br.ReadFloatVectorsUntilEof_<Vector4>(4, format);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertMatrix3x2(this IBinaryReader br, in Matrix3x2 expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadMatrix3x2());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix3x2 ReadMatrix3x2(this IBinaryReader br)
    => br.ReadFloatArrayStruct_<Matrix3x2>();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadMatrix3x2s(this IBinaryReader br, Span<Matrix3x2> dst)
    => br.ReadFloatArrayStructs_(dst);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix3x2[] ReadMatrix3x2s(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 24);
    var array = SequencesUtil.AllocateUninitializedArray<Matrix3x2>(checked((int) count));
    br.ReadMatrix3x2s(array);
    return array;
  }

  public static void ReadMatrix3x2sTransposed(this IBinaryReader br,
                                            Span<Matrix3x2> dst) {
    var floatSpan = dst.Cast<Matrix3x2, float>();
    br.ReadSingles(floatSpan);
    for (var i = 0; i < dst.Length; ++i) {
      var b = i * 6;
      dst[i] = new Matrix3x2(
          floatSpan[b], floatSpan[b + 3],
          floatSpan[b + 1], floatSpan[b + 4],
          floatSpan[b + 2], floatSpan[b + 5]);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix3x2[] ReadMatrix3x2sTransposed(this IBinaryReader br,
                                                   long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 24);
    var array = SequencesUtil.AllocateUninitializedArray<Matrix3x2>(checked((int) count));
    br.ReadMatrix3x2sTransposed(array);
    return array;
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertMatrix4x4(this IBinaryReader br, in Matrix4x4 expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadMatrix4x4());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4 ReadMatrix4x4(this IBinaryReader br)
    => br.ReadFloatArrayStruct_<Matrix4x4>();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadMatrix4x4s(this IBinaryReader br, Span<Matrix4x4> dst)
    => br.ReadFloatArrayStructs_(dst);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4[] ReadMatrix4x4s(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 64);
    var array = SequencesUtil.AllocateUninitializedArray<Matrix4x4>(checked((int) count));
    br.ReadMatrix4x4s(array);
    return array;
  }

  public static void ReadMatrix4x4sTransposed(this IBinaryReader br,
                                            Span<Matrix4x4> dst) {
    br.ReadMatrix4x4s(dst);
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = Matrix4x4.Transpose(dst[i]);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix4x4[] ReadMatrix4x4sTransposed(this IBinaryReader br,
                                                   long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 64);
    var array = SequencesUtil.AllocateUninitializedArray<Matrix4x4>(checked((int) count));
    br.ReadMatrix4x4sTransposed(array);
    return array;
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertQuaternion(this IBinaryReader br, in Quaternion expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadQuaternion());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertQuaternion(this IBinaryReader br, in Quaternion expectedValue, NumberType format)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadQuaternion(format));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Quaternion ReadQuaternion(this IBinaryReader br)
    => br.ReadFloatArrayStruct_<Quaternion>();

  public static Quaternion ReadQuaternion(this IBinaryReader br, NumberType format)
    => format == NumberType.Single
        ? br.ReadQuaternion()
        : new Quaternion(
            br.ReadSingle(format),
            br.ReadSingle(format),
            br.ReadSingle(format),
            br.ReadSingle(format));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadQuaternions(this IBinaryReader br,
                                     Span<Quaternion> dst)
    => br.ReadFloatArrayStructs_(dst);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Quaternion[]
      ReadQuaternions(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 16);
    var array = SequencesUtil.AllocateUninitializedArray<Quaternion>(checked((int) count));
    br.ReadQuaternions(array);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadQuaternions(this IBinaryReader br,
                                     Span<Quaternion> dst,
                                     NumberType format)
    => br.ReadSingles(dst.Cast<Quaternion, float>(), format);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Quaternion[] ReadQuaternions(this IBinaryReader br,
                                             long count,
                                             NumberType format) {
    if (format == NumberType.Single) {
      return br.ReadQuaternions(count);
    }

    SchemaBinaryReader.AssertCanReadElements_(br, count, 4 * format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<Quaternion>(checked((int) count));
    br.ReadQuaternions(array, format);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Quaternion[] ReadQuaternionsUntilEof(this IBinaryReader br, NumberType format)
    => br.ReadFloatVectorsUntilEof_<Quaternion>(4, format);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertGuid(this IBinaryReader br, in Guid expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, br.ReadGuid());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Guid ReadGuid(this IBinaryReader br) {
#if NET8_0_OR_GREATER
    Span<byte> bytes = stackalloc byte[16];
    br.ReadBytes(bytes);
    return new Guid(bytes, bigEndian: br.Endianness == Endianness.BigEndian);
#else
    var a = br.ReadInt32();
    var b = br.ReadInt16();
    var c = br.ReadInt16();
    Span<byte> d = stackalloc byte[8];
    br.ReadBytes(d);
    return new Guid(a, b, c, d[0], d[1], d[2], d[3], d[4], d[5], d[6], d[7]);
#endif
  }

  public static void ReadGuids(this IBinaryReader br, Span<Guid> dst) {
    if (BitConverter.IsLittleEndian && br.Endianness == Endianness.LittleEndian) {
      br.ReadBytes(dst.Cast<Guid, byte>());
      return;
    }

#if NET8_0_OR_GREATER
    const int batchCount = 8;
    Span<byte> buf = stackalloc byte[16 * batchCount];
    var isBigEndian = br.Endianness == Endianness.BigEndian;
    var offset = 0;
    while (offset < dst.Length) {
      var n = Math.Min(batchCount, dst.Length - offset);
      var byteSlice = buf.Slice(0, n * 16);
      br.ReadBytes(byteSlice);
      for (var i = 0; i < n; ++i) {
        dst[offset + i] = new Guid(byteSlice.Slice(i * 16, 16), isBigEndian);
      }
      offset += n;
    }
#else
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = br.ReadGuid();
    }
#endif
  }

  public static Guid[] ReadGuids(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 16);
    var array = SequencesUtil.AllocateUninitializedArray<Guid>(checked((int) count));
    br.ReadGuids(array);
    return array;
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Matrix3x2 ReadMatrix3x2Transposed(this IBinaryReader br) {
    Span<float> f = stackalloc float[6];
    br.ReadSingles(f);
    return new Matrix3x2(
        f[0], f[3],
        f[1], f[4],
        f[2], f[5]);
  }


#if NET5_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertSystemHalf(this IBinaryReader br, System.Half expectedValue) {
    var actual = br.ReadSystemHalf();
    if (System.Half.IsNaN(expectedValue) && System.Half.IsNaN(actual)) {
      return;
    }

    if (actual != expectedValue) {
      SchemaBinaryReader.ThrowAssertionFailed(
          $"Expected {actual} to be {expectedValue}");
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static System.Half ReadSystemHalf(this IBinaryReader br)
    => BitConverter.UInt16BitsToHalf(br.ReadUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadSystemHalves(this IBinaryReader br, Span<System.Half> dst)
    => br.ReadUInt16s(System.Runtime.InteropServices.MemoryMarshal.Cast<System.Half, ushort>(dst));

  public static System.Half[] ReadSystemHalves(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 2);
    var array = SequencesUtil.AllocateUninitializedArray<System.Half>(checked((int) count));
    br.ReadSystemHalves(array);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static bool TryReadSystemHalf(this IBinaryReader br, out System.Half value) {
    if (!br.TryReadUInt16(out var bits)) {
      value = default;
      return false;
    }
    value = BitConverter.UInt16BitsToHalf(bits);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static System.Half PeekSystemHalf(this IBinaryReader br)
    => BitConverter.UInt16BitsToHalf(br.PeekUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static bool TryPeekSystemHalf(this IBinaryReader br, out System.Half value) {
    if (!br.TryPeekUInt16(out var bits)) {
      value = default;
      return false;
    }
    value = BitConverter.UInt16BitsToHalf(bits);
    return true;
  }
#endif


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadUnmanagedStructs<T>(
      this IBinaryReader br,
      Span<T> dst,
      int componentStride)
      where T : unmanaged {
    if (dst.IsEmpty) {
      return;
    }

    var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(dst);
    if (componentStride <= 1) {
      br.ReadBytes(bytes);
    } else {
      br.FillBuffer(bytes, componentStride);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadFixedEndianUnmanagedStructs<T>(
      this IBinaryReader br,
      Span<T> dst,
      int componentStride,
      Endianness fixedEndianness)
      where T : unmanaged {
    if (dst.IsEmpty) {
      return;
    }

    var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(dst);
    br.ReadBytes(bytes);
    if (componentStride > 1 &&
        fixedEndianness != (BitConverter.IsLittleEndian ? Endianness.LittleEndian : Endianness.BigEndian)) {
      SpanElementReverser.ReverseElementsStatic(bytes, componentStride);
    }
  }

  public static unsafe T[] ReadUnmanagedStructsUntilEof<T>(
      this IBinaryReader br,
      int componentStride)
      where T : unmanaged {
    if (br is not SchemaBinaryReader { IsUnboundedNonSeekableScope_: true }) {
      var elemSize = sizeof(T);
      var count = (br.Length - br.Position) / elemSize;
      if (count <= 0) {
        return Array.Empty<T>();
      }

      var array = SequencesUtil.AllocateUninitializedArray<T>(checked((int) count));
      br.ReadUnmanagedStructs<T>(array, componentStride);
      return array;
    }

    var sbr = (SchemaBinaryReader) br;
    var list = new System.Collections.Generic.List<T>();
    while (!sbr.Eof) {
      if (!sbr.EnsureBufferedForPeek_(sizeof(T))) {
        break;
      }
      var item = default(T);
      var itemBytes = new Span<byte>(&item, sizeof(T));
      if (componentStride <= 1) {
        sbr.ReadBytes(itemBytes);
      } else {
        sbr.FillBuffer(itemBytes, componentStride);
      }
      list.Add(item);
    }

    return list.ToArray();
  }

#if NET7_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertUInt128(this IBinaryReader br, UInt128 expectedValue) {
    var actual = br.ReadUInt128();
    SchemaBinaryReader.Assert_(expectedValue, actual);
  }

  public static UInt128 ReadUInt128(this IBinaryReader br) {
#if NET8_0_OR_GREATER
    Span<byte> raw = stackalloc byte[16];
    br.ReadBytes(raw);
    return br.Endianness == Endianness.BigEndian
        ? System.Buffers.Binary.BinaryPrimitives.ReadUInt128BigEndian(raw)
        : System.Buffers.Binary.BinaryPrimitives.ReadUInt128LittleEndian(raw);
#else
    if (br.Endianness == Endianness.BigEndian) {
      var upper = br.ReadUInt64();
      var lower = br.ReadUInt64();
      return new UInt128(upper, lower);
    } else {
      var lower = br.ReadUInt64();
      var upper = br.ReadUInt64();
      return new UInt128(upper, lower);
    }
#endif
  }

  public static void ReadUInt128s(this IBinaryReader br, Span<UInt128> dst) {
    if (dst.IsEmpty) {
      return;
    }
#if NET8_0_OR_GREATER
    if (BitConverter.IsLittleEndian && br.Endianness == Endianness.LittleEndian) {
      br.ReadBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(dst));
      return;
    }

    const int batchCount = 16;
    Span<byte> buf = stackalloc byte[16 * batchCount];
    var isBigEndian = br.Endianness == Endianness.BigEndian;
    var offset = 0;
    while (offset < dst.Length) {
      var n = Math.Min(batchCount, dst.Length - offset);
      var slice = buf.Slice(0, n * 16);
      br.ReadBytes(slice);
      for (var i = 0; i < n; ++i) {
        var elem = slice.Slice(i * 16, 16);
        dst[offset + i] = isBigEndian
            ? System.Buffers.Binary.BinaryPrimitives.ReadUInt128BigEndian(elem)
            : System.Buffers.Binary.BinaryPrimitives.ReadUInt128LittleEndian(elem);
      }
      offset += n;
    }
#else
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = br.ReadUInt128();
    }
#endif
  }

  public static UInt128[] ReadUInt128s(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 16);
    var array = SequencesUtil.AllocateUninitializedArray<UInt128>(checked((int) count));
    br.ReadUInt128s(array);
    return array;
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void AssertInt128(this IBinaryReader br, Int128 expectedValue) {
    var actual = br.ReadInt128();
    SchemaBinaryReader.Assert_(expectedValue, actual);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Int128 ReadInt128(this IBinaryReader br)
    => unchecked((Int128) br.ReadUInt128());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void ReadInt128s(this IBinaryReader br, Span<Int128> dst)
    => br.ReadUInt128s(System.Runtime.InteropServices.MemoryMarshal.Cast<Int128, UInt128>(dst));

  public static Int128[] ReadInt128s(this IBinaryReader br, long count) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, 16);
    var array = SequencesUtil.AllocateUninitializedArray<Int128>(checked((int) count));
    br.ReadInt128s(array);
    return array;
  }

  public static bool TryReadUInt128(this IBinaryReader br, out UInt128 value) {
    Span<byte> raw = stackalloc byte[16];
    if (!br.TryReadBytes(raw)) {
      value = default;
      return false;
    }
#if NET8_0_OR_GREATER
    value = br.Endianness == Endianness.BigEndian
        ? System.Buffers.Binary.BinaryPrimitives.ReadUInt128BigEndian(raw)
        : System.Buffers.Binary.BinaryPrimitives.ReadUInt128LittleEndian(raw);
#else
    if (br.Endianness == Endianness.BigEndian) {
      var upper = System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(raw.Slice(0, 8));
      var lower = System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(raw.Slice(8, 8));
      value = new UInt128(upper, lower);
    } else {
      var lower = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(raw.Slice(0, 8));
      var upper = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(raw.Slice(8, 8));
      value = new UInt128(upper, lower);
    }
#endif
    return true;
  }

  public static UInt128 PeekUInt128(this IBinaryReader br) {
    Span<byte> raw = stackalloc byte[16];
    br.PeekBytes(raw);
    if (br.Endianness == Endianness.BigEndian) {
      var upper = System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(raw.Slice(0, 8));
      var lower = System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(raw.Slice(8, 8));
      return new UInt128(upper, lower);
    } else {
      var lower = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(raw.Slice(0, 8));
      var upper = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(raw.Slice(8, 8));
      return new UInt128(upper, lower);
    }
  }

  public static bool TryPeekUInt128(this IBinaryReader br, out UInt128 value) {
    Span<byte> raw = stackalloc byte[16];
    if (!br.TryPeekBytes(raw)) {
      value = default;
      return false;
    }
    if (br.Endianness == Endianness.BigEndian) {
      var upper = System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(raw.Slice(0, 8));
      var lower = System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(raw.Slice(8, 8));
      value = new UInt128(upper, lower);
    } else {
      var lower = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(raw.Slice(0, 8));
      var upper = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(raw.Slice(8, 8));
      value = new UInt128(upper, lower);
    }
    return true;
  }

  public static bool TryReadInt128(this IBinaryReader br, out Int128 value) {
    if (!br.TryReadUInt128(out var u)) {
      value = default;
      return false;
    }
    value = unchecked((Int128) u);
    return true;
  }

  public static Int128 PeekInt128(this IBinaryReader br)
    => unchecked((Int128) br.PeekUInt128());

  public static bool TryPeekInt128(this IBinaryReader br, out Int128 value) {
    if (!br.TryPeekUInt128(out var u)) {
      value = default;
      return false;
    }
    value = unchecked((Int128) u);
    return true;
  }
#endif
}