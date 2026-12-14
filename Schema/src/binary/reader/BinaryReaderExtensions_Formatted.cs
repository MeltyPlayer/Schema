using System;
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;

using schema.util.sequences;


namespace schema.binary;

public static partial class BinaryReaderExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static int GetByteSize_(this NumberType format)
    => format switch {
        NumberType.SByte or NumberType.Byte or NumberType.SNorm8 or NumberType.UNorm8
            => 1,
        NumberType.Int16 or NumberType.UInt16 or NumberType.Half
            or NumberType.SNorm16 or NumberType.UNorm16
            => 2,
        NumberType.Int24 or NumberType.UInt24
            => 3,
        NumberType.Int32 or NumberType.UInt32 or NumberType.Single
            => 4,
        NumberType.Int64 or NumberType.UInt64 or NumberType.Double
            => 8,
        _ => 1,
    };

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static int GetByteSize_(this IntegerType format)
    => format switch {
        IntegerType.SByte or IntegerType.Byte => 1,
        IntegerType.Int16 or IntegerType.UInt16 => 2,
        IntegerType.Int24 or IntegerType.UInt24 => 3,
        IntegerType.Int32 or IntegerType.UInt32 => 4,
        IntegerType.Int64 or IntegerType.UInt64 => 8,
        _                                       => 1,
    };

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
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.SByte: {
        var raw = dst.Cast<float, sbyte>().Slice(dst.Length * 3);
        br.ReadSBytes(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.Int16: {
        var raw = dst.Cast<float, short>().Slice(dst.Length);
        br.ReadInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
          dst[i] = raw[i];
        }
        return;
      }
      case NumberType.UInt16: {
        var raw = dst.Cast<float, ushort>().Slice(dst.Length);
        br.ReadUInt16s(raw);
        for (var i = 0; i < dst.Length; ++i) {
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
        for (var i = 0; i < dst.Length; ++i) {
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
        for (var i = 0; i < dst.Length; ++i) {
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
}
