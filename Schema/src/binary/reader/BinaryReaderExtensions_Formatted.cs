using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if NET8_0_OR_GREATER
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
#endif

using CommunityToolkit.HighPerformance;

using schema.util.sequences;


namespace schema.binary;

public static partial class BinaryReaderExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static bool TryGetFixedByteSize_(this NumberType format, out int byteSize) {
    switch (format) {
      case NumberType.SByte:
      case NumberType.Byte:
      case NumberType.SNorm8:
      case NumberType.UNorm8:
        byteSize = 1;
        return true;
      case NumberType.Int16:
      case NumberType.UInt16:
      case NumberType.Half:
      case NumberType.SNorm16:
      case NumberType.UNorm16:
        byteSize = 2;
        return true;
      case NumberType.Int24:
      case NumberType.UInt24:
        byteSize = 3;
        return true;
      case NumberType.Int32:
      case NumberType.UInt32:
      case NumberType.Single:
        byteSize = 4;
        return true;
      case NumberType.Int64:
      case NumberType.UInt64:
      case NumberType.Double:
        byteSize = 8;
        return true;
      default:
        byteSize = 0;
        return false;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static bool TryGetFixedByteSize_(this IntegerType format, out int byteSize) {
    switch (format) {
      case IntegerType.SByte:
      case IntegerType.Byte:
        byteSize = 1;
        return true;
      case IntegerType.Int16:
      case IntegerType.UInt16:
        byteSize = 2;
        return true;
      case IntegerType.Int24:
      case IntegerType.UInt24:
        byteSize = 3;
        return true;
      case IntegerType.Int32:
      case IntegerType.UInt32:
        byteSize = 4;
        return true;
      case IntegerType.Int64:
      case IntegerType.UInt64:
        byteSize = 8;
        return true;
      default:
        byteSize = 0;
        return false;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static int GetByteSize_(this NumberType format)
    => format.TryGetFixedByteSize_(out var size) ? size : 1;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static int GetByteSize_(this IntegerType format)
    => format.TryGetFixedByteSize_(out var size) ? size : 1;

  public static void AssertSingle(
      this IBinaryReader br,
      float expectedValue,
      NumberType format)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, br.ReadSingle(format));

  public static float ReadSingle(this IBinaryReader br, NumberType format)
    => format switch {
        NumberType.SByte    => br.ReadSByte(),
        NumberType.Byte     => br.ReadByte(),
        NumberType.Int16    => br.ReadInt16(),
        NumberType.UInt16   => br.ReadUInt16(),
        NumberType.Int24    => br.ReadInt24(),
        NumberType.UInt24   => br.ReadUInt24(),
        NumberType.Int32    => br.ReadInt32(),
        NumberType.UInt32   => br.ReadUInt32(),
        NumberType.Int64    => br.ReadInt64(),
        NumberType.UInt64   => br.ReadUInt64(),
        NumberType.ULeb128  => br.ReadULeb128(),
        NumberType.SLeb128  => br.ReadSLeb128(),
        NumberType.Vlq      => br.ReadVlq(),
        NumberType.ZigZag32 => br.ReadZigZag32(),
        NumberType.ZigZag64 => br.ReadZigZag64(),
        NumberType.Half     => br.ReadHalf(),
        NumberType.Single   => br.ReadSingle(),
        NumberType.Double   => (float) br.ReadDouble(),
        NumberType.SNorm8   => br.ReadSNorm8(),
        NumberType.UNorm8   => br.ReadUNorm8(),
        NumberType.SNorm16  => br.ReadSNorm16(),
        NumberType.UNorm16  => br.ReadUNorm16(),
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
    };

  public static void AssertDouble(
      this IBinaryReader br,
      double expectedValue,
      NumberType format)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, br.ReadDouble(format));

  public static double ReadDouble(this IBinaryReader br, NumberType format)
    => format switch {
        NumberType.Double   => br.ReadDouble(),
        NumberType.Int64    => br.ReadInt64(),
        NumberType.UInt64   => br.ReadUInt64(),
        NumberType.Int32    => br.ReadInt32(),
        NumberType.UInt32   => br.ReadUInt32(),
        NumberType.ULeb128  => br.ReadULeb128(),
        NumberType.SLeb128  => br.ReadSLeb128(),
        NumberType.Vlq      => br.ReadVlq(),
        NumberType.ZigZag32 => br.ReadZigZag32(),
        NumberType.ZigZag64 => br.ReadZigZag64(),
        _                   => br.ReadSingle(format),
    };

  public static float[] ReadSinglesUntilEof(
      this IBinaryReader br,
      NumberType format)
    => br.ReadUntilEof_(
        format,
        static (NumberType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadSingles(count, f),
        static (r, f) => r.ReadSingle(f));

  public static double[] ReadDoublesUntilEof(
      this IBinaryReader br,
      NumberType format)
    => br.ReadUntilEof_(
        format,
        static (NumberType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadDoubles(count, f),
        static (r, f) => r.ReadDouble(f));

  private delegate bool TryGetFormatSize_<TFormat>(TFormat format, out int byteSize);

  private static T[] ReadUntilEof_<T, TFormat>(
      this IBinaryReader br,
      TFormat format,
      TryGetFormatSize_<TFormat> tryGetSize,
      Func<IBinaryReader, long, TFormat, T[]> readFixed,
      Func<IBinaryReader, TFormat, T> readSingle) {
    if (br is not SchemaBinaryReader { IsUnboundedNonSeekableScope_: true } &&
        tryGetSize(format, out var byteSize)) {
      var count = (br.Length - br.Position) / byteSize;
      return count <= 0 ? Array.Empty<T>() : readFixed(br, count, format);
    }

    var list = new System.Collections.Generic.List<T>();
    while (!br.Eof) {
      list.Add(readSingle(br, format));
    }
    return list.ToArray();
  }

  public static float[] ReadSingles(
      this IBinaryReader br,
      long count,
      NumberType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<float>(checked((int) count));
    br.ReadSingles(array, format);
    return array;
  }

  public static void ReadSingles(
      this IBinaryReader br,
      Span<float> dst,
      NumberType format) {
    if (dst.IsEmpty) {
      return;
    }

    switch (format) {
      case NumberType.Single:  br.ReadSingles(dst); return;
      case NumberType.Half:    br.ReadHalves(dst); return;
      case NumberType.SNorm8:  br.ReadSNorm8s(dst); return;
      case NumberType.UNorm8:  br.ReadUNorm8s(dst); return;
      case NumberType.SNorm16: br.ReadSNorm16s(dst); return;
      case NumberType.UNorm16: br.ReadUNorm16s(dst); return;
      case NumberType.Byte: {
        var raw = dst.Cast<float, byte>().Slice(dst.Length * 3);
        br.ReadBytes(raw);
        var i = 0;
#if NET8_0_OR_GREATER
        if (Avx2.IsSupported) {
          ref var rawRef = ref MemoryMarshal.GetReference(raw);
          ref var dstRef = ref MemoryMarshal.GetReference(dst);
          var limit = dst.Length - 8;
          for (; i <= limit; i += 8) {
            var raw64 = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref rawRef, i));
            var vInt = Avx2.ConvertToVector256Int32(Vector128.CreateScalar(raw64).AsByte());
            Avx.ConvertToVector256Single(vInt).StoreUnsafe(ref dstRef, (nuint) i);
          }
        }
#endif
        for (; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.SByte: {
        var raw = dst.Cast<float, sbyte>().Slice(dst.Length * 3);
        br.ReadSBytes(raw);
        var i = 0;
#if NET8_0_OR_GREATER
        if (Avx2.IsSupported) {
          ref var rawRef = ref Unsafe.As<sbyte, byte>(ref MemoryMarshal.GetReference(raw));
          ref var dstRef = ref MemoryMarshal.GetReference(dst);
          var limit = dst.Length - 8;
          for (; i <= limit; i += 8) {
            var raw64 = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref rawRef, i));
            var vInt = Avx2.ConvertToVector256Int32(Vector128.CreateScalar(raw64).AsSByte());
            Avx.ConvertToVector256Single(vInt).StoreUnsafe(ref dstRef, (nuint) i);
          }
        }
#endif
        for (; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.Int16: {
        var raw = dst.Cast<float, short>().Slice(dst.Length);
        br.ReadInt16s(raw);
        var i = 0;
#if NET8_0_OR_GREATER
        if (Avx2.IsSupported) {
          ref var rawRef = ref MemoryMarshal.GetReference(raw);
          ref var dstRef = ref MemoryMarshal.GetReference(dst);
          var limit = dst.Length - 8;
          for (; i <= limit; i += 8) {
            var vInt = Avx2.ConvertToVector256Int32(Vector128.LoadUnsafe(ref rawRef, (nuint) i));
            Avx.ConvertToVector256Single(vInt).StoreUnsafe(ref dstRef, (nuint) i);
          }
        }
#endif
        for (; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.UInt16: {
        var raw = dst.Cast<float, ushort>().Slice(dst.Length);
        br.ReadUInt16s(raw);
        var i = 0;
#if NET8_0_OR_GREATER
        if (Avx2.IsSupported) {
          ref var rawRef = ref MemoryMarshal.GetReference(raw);
          ref var dstRef = ref MemoryMarshal.GetReference(dst);
          var limit = dst.Length - 8;
          for (; i <= limit; i += 8) {
            var vInt = Avx2.ConvertToVector256Int32(Vector128.LoadUnsafe(ref rawRef, (nuint) i));
            Avx.ConvertToVector256Single(vInt).StoreUnsafe(ref dstRef, (nuint) i);
          }
        }
#endif
        for (; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.Int24: {
        var raw = dst.Cast<float, int>();
        br.ReadInt24s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.UInt24: {
        var raw = dst.Cast<float, uint>();
        br.ReadUInt24s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.Int32: {
        var raw = dst.Cast<float, int>();
        br.ReadInt32s(raw);
        var i = 0;
#if NET8_0_OR_GREATER
        if (Avx.IsSupported) {
          ref var rawRef = ref MemoryMarshal.GetReference(raw);
          ref var dstRef = ref MemoryMarshal.GetReference(dst);
          var limit = dst.Length - 8;
          for (; i <= limit; i += 8) {
            Avx.ConvertToVector256Single(Vector256.LoadUnsafe(ref rawRef, (nuint) i))
               .StoreUnsafe(ref dstRef, (nuint) i);
          }
        }
#endif
        for (; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.UInt32: {
        var raw = dst.Cast<float, uint>();
        br.ReadUInt32s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.Int64: {
        Span<long> chunk = stackalloc long[64];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          br.ReadInt64s(chunk.Slice(0, batch));
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = chunk[i];
          }
          offset += batch;
        }
        return;
      }
      case NumberType.UInt64: {
        Span<ulong> chunk = stackalloc ulong[64];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          br.ReadUInt64s(chunk.Slice(0, batch));
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = chunk[i];
          }
          offset += batch;
        }
        return;
      }
      case NumberType.Double: {
        Span<double> chunk = stackalloc double[64];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          br.ReadDoubles(chunk.Slice(0, batch));
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = (float) chunk[i];
          }
          offset += batch;
        }
        return;
      }
      case NumberType.ULeb128:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadULeb128(); }
        return;
      case NumberType.SLeb128:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadSLeb128(); }
        return;
      case NumberType.Vlq:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadVlq(); }
        return;
      case NumberType.ZigZag32:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadZigZag32(); }
        return;
      case NumberType.ZigZag64:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadZigZag64(); }
        return;
      default:
        throw new ArgumentOutOfRangeException(nameof(format), format, null);
    }
  }

  public static double[] ReadDoubles(
      this IBinaryReader br,
      long count,
      NumberType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<double>(checked((int) count));
    br.ReadDoubles(array, format);
    return array;
  }

  public static void ReadDoubles(
      this IBinaryReader br,
      Span<double> dst,
      NumberType format) {
    if (dst.IsEmpty) {
      return;
    }

    switch (format) {
      case NumberType.Double: br.ReadDoubles(dst); return;
      case NumberType.Single: {
        var raw = dst.Cast<double, float>().Slice(dst.Length);
        br.ReadSingles(raw);
        var i = 0;
#if NET8_0_OR_GREATER
        if (Avx.IsSupported) {
          ref var rawRef = ref MemoryMarshal.GetReference(raw);
          ref var dstRef = ref MemoryMarshal.GetReference(dst);
          var limit = dst.Length - 4;
          for (; i <= limit; i += 4) {
            Avx.ConvertToVector256Double(Vector128.LoadUnsafe(ref rawRef, (nuint) i))
               .StoreUnsafe(ref dstRef, (nuint) i);
          }
        }
#endif
        for (; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.Int64: {
        var raw = dst.Cast<double, long>();
        br.ReadInt64s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.UInt64: {
        var raw = dst.Cast<double, ulong>();
        br.ReadUInt64s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.Int32: {
        Span<int> chunk = stackalloc int[128];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          var slice = chunk.Slice(0, batch);
          br.ReadInt32s(slice);
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = slice[i];
          }
          offset += batch;
        }
        return;
      }
      case NumberType.UInt32: {
        Span<uint> chunk = stackalloc uint[128];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          var slice = chunk.Slice(0, batch);
          br.ReadUInt32s(slice);
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = slice[i];
          }
          offset += batch;
        }
        return;
      }
      case NumberType.ULeb128:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadULeb128(); }
        return;
      case NumberType.SLeb128:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadSLeb128(); }
        return;
      case NumberType.Vlq:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadVlq(); }
        return;
      case NumberType.ZigZag32:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadZigZag32(); }
        return;
      case NumberType.ZigZag64:
        for (var i = 0; i < dst.Length; ++i) { dst[i] = br.ReadZigZag64(); }
        return;
      default: {
        Span<float> chunk = stackalloc float[128];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          var slice = chunk.Slice(0, batch);
          br.ReadSingles(slice, format);
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = slice[i];
          }
          offset += batch;
        }
        return;
      }
    }
  }

  public static byte[] ReadBytes(
      this IBinaryReader br,
      long count,
      IntegerType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<byte>(checked((int) count));
    br.ReadBytes(array, format);
    return array;
  }

  public static void ReadBytes(
      this IBinaryReader br,
      Span<byte> dst,
      IntegerType format) {
    if (dst.IsEmpty) {
      return;
    }

    if (format is IntegerType.Byte or IntegerType.SByte) {
      br.ReadBytes(dst);
      return;
    }

    Span<ulong> chunk = stackalloc ulong[64];
    var offset = 0;
    while (offset < dst.Length) {
      var batch = Math.Min(chunk.Length, dst.Length - offset);
      var slice = chunk.Slice(0, batch);
      br.ReadUInt64s(slice, format);
      for (var i = 0; i < batch; ++i) {
        dst[offset + i] = unchecked((byte) slice[i]);
      }
      offset += batch;
    }
  }

  public static sbyte[] ReadSBytes(
      this IBinaryReader br,
      long count,
      IntegerType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<sbyte>(checked((int) count));
    br.ReadSBytes(array, format);
    return array;
  }

  public static void ReadSBytes(
      this IBinaryReader br,
      Span<sbyte> dst,
      IntegerType format) {
    if (dst.IsEmpty) {
      return;
    }

    if (format is IntegerType.Byte or IntegerType.SByte) {
      br.ReadSBytes(dst);
      return;
    }

    Span<long> chunk = stackalloc long[64];
    var offset = 0;
    while (offset < dst.Length) {
      var batch = Math.Min(chunk.Length, dst.Length - offset);
      var slice = chunk.Slice(0, batch);
      br.ReadInt64s(slice, format);
      for (var i = 0; i < batch; ++i) {
        dst[offset + i] = unchecked((sbyte) slice[i]);
      }
      offset += batch;
    }
  }

  public static short[] ReadInt16s(
      this IBinaryReader br,
      long count,
      IntegerType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<short>(checked((int) count));
    br.ReadInt16s(array, format);
    return array;
  }

  public static void ReadInt16s(
      this IBinaryReader br,
      Span<short> dst,
      IntegerType format) {
    if (dst.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.Int16:
      case IntegerType.UInt16:
        br.ReadInt16s(dst);
        return;
      case IntegerType.Byte: {
        var raw = dst.Cast<short, byte>().Slice(dst.Length);
        br.ReadBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.SByte: {
        var raw = dst.Cast<short, sbyte>().Slice(dst.Length);
        br.ReadSBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      default: {
        Span<long> chunk = stackalloc long[64];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          var slice = chunk.Slice(0, batch);
          br.ReadInt64s(slice, format);
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = unchecked((short) slice[i]);
          }
          offset += batch;
        }
        return;
      }
    }
  }

  public static ushort[] ReadUInt16s(
      this IBinaryReader br,
      long count,
      IntegerType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<ushort>(checked((int) count));
    br.ReadUInt16s(array, format);
    return array;
  }

  public static void ReadUInt16s(
      this IBinaryReader br,
      Span<ushort> dst,
      IntegerType format) {
    if (dst.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.UInt16:
      case IntegerType.Int16:
        br.ReadUInt16s(dst);
        return;
      case IntegerType.Byte: {
        var raw = dst.Cast<ushort, byte>().Slice(dst.Length);
        br.ReadBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.SByte: {
        var raw = dst.Cast<ushort, sbyte>().Slice(dst.Length);
        br.ReadSBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((ushort) raw[i]);
        }
        return;
      }
      default: {
        Span<ulong> chunk = stackalloc ulong[64];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          var slice = chunk.Slice(0, batch);
          br.ReadUInt64s(slice, format);
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = unchecked((ushort) slice[i]);
          }
          offset += batch;
        }
        return;
      }
    }
  }

  public static int[] ReadInt32s(
      this IBinaryReader br,
      long count,
      IntegerType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<int>(checked((int) count));
    br.ReadInt32s(array, format);
    return array;
  }

  public static void ReadInt32s(
      this IBinaryReader br,
      Span<int> dst,
      IntegerType format) {
    if (dst.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.Int32:
      case IntegerType.UInt32:
        br.ReadInt32s(dst);
        return;
      case IntegerType.Int24:
        br.ReadInt24s(dst);
        return;
      case IntegerType.UInt24:
        br.ReadUInt24s(dst.Cast<int, uint>());
        return;
      case IntegerType.Byte: {
        var raw = dst.Cast<int, byte>().Slice(dst.Length * 3);
        br.ReadBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.SByte: {
        var raw = dst.Cast<int, sbyte>().Slice(dst.Length * 3);
        br.ReadSBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.Int16: {
        var raw = dst.Cast<int, short>().Slice(dst.Length);
        br.ReadInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.UInt16: {
        var raw = dst.Cast<int, ushort>().Slice(dst.Length);
        br.ReadUInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      default: {
        Span<long> chunk = stackalloc long[64];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          var slice = chunk.Slice(0, batch);
          br.ReadInt64s(slice, format);
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = unchecked((int) slice[i]);
          }
          offset += batch;
        }
        return;
      }
    }
  }

  public static uint[] ReadUInt32s(
      this IBinaryReader br,
      long count,
      IntegerType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<uint>(checked((int) count));
    br.ReadUInt32s(array, format);
    return array;
  }

  public static void ReadUInt32s(
      this IBinaryReader br,
      Span<uint> dst,
      IntegerType format) {
    if (dst.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.UInt32:
      case IntegerType.Int32:
        br.ReadUInt32s(dst);
        return;
      case IntegerType.UInt24:
        br.ReadUInt24s(dst);
        return;
      case IntegerType.Int24:
        br.ReadInt24s(dst.Cast<uint, int>());
        return;
      case IntegerType.Byte: {
        var raw = dst.Cast<uint, byte>().Slice(dst.Length * 3);
        br.ReadBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.SByte: {
        var raw = dst.Cast<uint, sbyte>().Slice(dst.Length * 3);
        br.ReadSBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((uint) raw[i]);
        }
        return;
      }
      case IntegerType.Int16: {
        var raw = dst.Cast<uint, short>().Slice(dst.Length);
        br.ReadInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((uint) raw[i]);
        }
        return;
      }
      case IntegerType.UInt16: {
        var raw = dst.Cast<uint, ushort>().Slice(dst.Length);
        br.ReadUInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      default: {
        Span<ulong> chunk = stackalloc ulong[64];
        var offset = 0;
        while (offset < dst.Length) {
          var batch = Math.Min(chunk.Length, dst.Length - offset);
          var slice = chunk.Slice(0, batch);
          br.ReadUInt64s(slice, format);
          for (var i = 0; i < batch; ++i) {
            dst[offset + i] = unchecked((uint) slice[i]);
          }
          offset += batch;
        }
        return;
      }
    }
  }

  public static long[] ReadInt64s(
      this IBinaryReader br,
      long count,
      IntegerType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<long>(checked((int) count));
    br.ReadInt64s(array, format);
    return array;
  }

  public static void ReadInt64s(
      this IBinaryReader br,
      Span<long> dst,
      IntegerType format) {
    if (dst.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.Int64:
      case IntegerType.UInt64:
        br.ReadInt64s(dst);
        return;
      case IntegerType.Byte: {
        var raw = dst.Cast<long, byte>().Slice(dst.Length * 7);
        br.ReadBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.SByte: {
        var raw = dst.Cast<long, sbyte>().Slice(dst.Length * 7);
        br.ReadSBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.Int16: {
        var raw = dst.Cast<long, short>().Slice(dst.Length * 3);
        br.ReadInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.UInt16: {
        var raw = dst.Cast<long, ushort>().Slice(dst.Length * 3);
        br.ReadUInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.Int24: {
        var raw = dst.Cast<long, int>().Slice(dst.Length);
        br.ReadInt24s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.UInt24: {
        var raw = dst.Cast<long, uint>().Slice(dst.Length);
        br.ReadUInt24s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.Int32: {
        var raw = dst.Cast<long, int>().Slice(dst.Length);
        br.ReadInt32s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.UInt32: {
        var raw = dst.Cast<long, uint>().Slice(dst.Length);
        br.ReadUInt32s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.ULeb128:
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((long) br.ReadULeb128());
        }
        return;
      case IntegerType.SLeb128:
        br.ReadSLeb128s(dst);
        return;
      case IntegerType.Vlq:
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((long) br.ReadVlq());
        }
        return;
      case IntegerType.ZigZag32:
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = br.ReadZigZag32();
        }
        return;
      case IntegerType.ZigZag64:
        br.ReadZigZag64s(dst);
        return;
      default:
        throw new ArgumentOutOfRangeException(nameof(format), format, null);
    }
  }

  public static ulong[] ReadUInt64s(
      this IBinaryReader br,
      long count,
      IntegerType format) {
    SchemaBinaryReader.AssertCanReadElements_(br, count, format.GetByteSize_());
    var array = SequencesUtil.AllocateUninitializedArray<ulong>(checked((int) count));
    br.ReadUInt64s(array, format);
    return array;
  }

  public static void ReadUInt64s(
      this IBinaryReader br,
      Span<ulong> dst,
      IntegerType format) {
    if (dst.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.UInt64:
      case IntegerType.Int64:
        br.ReadUInt64s(dst);
        return;
      case IntegerType.Byte: {
        var raw = dst.Cast<ulong, byte>().Slice(dst.Length * 7);
        br.ReadBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.SByte: {
        var raw = dst.Cast<ulong, sbyte>().Slice(dst.Length * 7);
        br.ReadSBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((ulong) raw[i]);
        }
        return;
      }
      case IntegerType.Int16: {
        var raw = dst.Cast<ulong, short>().Slice(dst.Length * 3);
        br.ReadInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((ulong) raw[i]);
        }
        return;
      }
      case IntegerType.UInt16: {
        var raw = dst.Cast<ulong, ushort>().Slice(dst.Length * 3);
        br.ReadUInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.Int24: {
        var raw = dst.Cast<ulong, int>().Slice(dst.Length);
        br.ReadInt24s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((ulong) raw[i]);
        }
        return;
      }
      case IntegerType.UInt24: {
        var raw = dst.Cast<ulong, uint>().Slice(dst.Length);
        br.ReadUInt24s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.Int32: {
        var raw = dst.Cast<ulong, int>().Slice(dst.Length);
        br.ReadInt32s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((ulong) raw[i]);
        }
        return;
      }
      case IntegerType.UInt32: {
        var raw = dst.Cast<ulong, uint>().Slice(dst.Length);
        br.ReadUInt32s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case IntegerType.ULeb128:
        br.ReadULeb128s(dst);
        return;
      case IntegerType.SLeb128:
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((ulong) br.ReadSLeb128());
        }
        return;
      case IntegerType.Vlq:
        br.ReadVlqs(dst);
        return;
      case IntegerType.ZigZag32:
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((ulong) br.ReadZigZag32());
        }
        return;
      case IntegerType.ZigZag64:
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = unchecked((ulong) br.ReadZigZag64());
        }
        return;
      default:
        throw new ArgumentOutOfRangeException(nameof(format), format, null);
    }
  }

  public static byte[] ReadBytesUntilEof(
      this IBinaryReader br,
      IntegerType format)
    => br.ReadUntilEof_(
        format,
        static (IntegerType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadBytes(count, f),
        static (r, f) => unchecked((byte) r.ReadUInt64(f)));

  public static sbyte[] ReadSBytesUntilEof(
      this IBinaryReader br,
      IntegerType format)
    => br.ReadUntilEof_(
        format,
        static (IntegerType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadSBytes(count, f),
        static (r, f) => unchecked((sbyte) r.ReadInt64(f)));

  public static short[] ReadInt16sUntilEof(
      this IBinaryReader br,
      IntegerType format)
    => br.ReadUntilEof_(
        format,
        static (IntegerType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadInt16s(count, f),
        static (r, f) => unchecked((short) r.ReadInt64(f)));

  public static ushort[] ReadUInt16sUntilEof(
      this IBinaryReader br,
      IntegerType format)
    => br.ReadUntilEof_(
        format,
        static (IntegerType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadUInt16s(count, f),
        static (r, f) => unchecked((ushort) r.ReadUInt64(f)));

  public static int[] ReadInt32sUntilEof(
      this IBinaryReader br,
      IntegerType format)
    => br.ReadUntilEof_(
        format,
        static (IntegerType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadInt32s(count, f),
        static (r, f) => unchecked((int) r.ReadInt64(f)));

  public static uint[] ReadUInt32sUntilEof(
      this IBinaryReader br,
      IntegerType format)
    => br.ReadUntilEof_(
        format,
        static (IntegerType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadUInt32s(count, f),
        static (r, f) => unchecked((uint) r.ReadUInt64(f)));

  public static long[] ReadInt64sUntilEof(
      this IBinaryReader br,
      IntegerType format)
    => br.ReadUntilEof_(
        format,
        static (IntegerType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadInt64s(count, f),
        static (r, f) => r.ReadInt64(f));

  public static ulong[] ReadUInt64sUntilEof(
      this IBinaryReader br,
      IntegerType format)
    => br.ReadUntilEof_(
        format,
        static (IntegerType f, out int size) => f.TryGetFixedByteSize_(out size),
        static (r, count, f) => r.ReadUInt64s(count, f),
        static (r, f) => r.ReadUInt64(f));
}
