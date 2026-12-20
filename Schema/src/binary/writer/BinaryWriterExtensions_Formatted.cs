using System;

using CommunityToolkit.HighPerformance;


namespace schema.binary;

public static partial class BinaryWriterExtensions {
  public static void WriteSingle(
      this IBinaryWriter bw,
      float value,
      NumberType format) {
    switch (format) {
      case NumberType.SByte:    bw.WriteSByte((sbyte) value); break;
      case NumberType.Byte:     bw.WriteByte((byte) value); break;
      case NumberType.Int16:    bw.WriteInt16((short) value); break;
      case NumberType.UInt16:   bw.WriteUInt16((ushort) value); break;
      case NumberType.Int24:    bw.WriteInt24((int) value); break;
      case NumberType.UInt24:   bw.WriteUInt24((uint) value); break;
      case NumberType.Int32:    bw.WriteInt32((int) value); break;
      case NumberType.UInt32:   bw.WriteUInt32((uint) value); break;
      case NumberType.Int64:    bw.WriteInt64((long) value); break;
      case NumberType.UInt64:   bw.WriteUInt64((ulong) value); break;
      case NumberType.ULeb128:  bw.WriteULeb128((ulong) value); break;
      case NumberType.SLeb128:  bw.WriteSLeb128((long) value); break;
      case NumberType.Vlq:      bw.WriteVlq((ulong) value); break;
      case NumberType.ZigZag32: bw.WriteZigZag32((int) value); break;
      case NumberType.ZigZag64: bw.WriteZigZag64((long) value); break;
      case NumberType.Half:     bw.WriteHalf(value); break;
      case NumberType.Single:   bw.WriteSingle(value); break;
      case NumberType.Double:   bw.WriteDouble(value); break;
      case NumberType.SNorm8:   bw.WriteSNorm8(value); break;
      case NumberType.UNorm8:   bw.WriteUNorm8(value); break;
      case NumberType.SNorm16:  bw.WriteSNorm16(value); break;
      case NumberType.UNorm16:  bw.WriteUNorm16(value); break;
      default:
        throw new ArgumentOutOfRangeException(nameof(format), format, null);
    }
  }

  public static void WriteDouble(
      this IBinaryWriter bw,
      double value,
      NumberType format) {
    switch (format) {
      case NumberType.Double:   bw.WriteDouble(value); break;
      case NumberType.Int64:    bw.WriteInt64((long) value); break;
      case NumberType.UInt64:   bw.WriteUInt64((ulong) value); break;
      case NumberType.Int32:    bw.WriteInt32((int) value); break;
      case NumberType.UInt32:   bw.WriteUInt32((uint) value); break;
      case NumberType.ULeb128:  bw.WriteULeb128((ulong) value); break;
      case NumberType.SLeb128:  bw.WriteSLeb128((long) value); break;
      case NumberType.Vlq:      bw.WriteVlq((ulong) value); break;
      case NumberType.ZigZag32: bw.WriteZigZag32((int) value); break;
      case NumberType.ZigZag64: bw.WriteZigZag64((long) value); break;
      default:                  bw.WriteSingle((float) value, format); break;
    }
  }

  public static void WriteSingles(
      this IBinaryWriter bw,
      ReadOnlySpan<float> values,
      NumberType format) {
    if (values.IsEmpty) {
      return;
    }

    switch (format) {
      case NumberType.Single:  bw.WriteSingles(values); return;
      case NumberType.Half:    bw.WriteHalves(values); return;
      case NumberType.SNorm8:  bw.WriteSNorm8s(values); return;
      case NumberType.UNorm8:  bw.WriteUNorm8s(values); return;
      case NumberType.SNorm16: bw.WriteSNorm16s(values); return;
      case NumberType.UNorm16: bw.WriteUNorm16s(values); return;
      case NumberType.Byte: {
        Span<byte> chunk = stackalloc byte[256];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (byte) values[offset + i];
          }
          bw.WriteBytes(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.SByte: {
        Span<sbyte> chunk = stackalloc sbyte[256];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (sbyte) values[offset + i];
          }
          bw.WriteSBytes(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.Int16: {
        Span<short> chunk = stackalloc short[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (short) values[offset + i];
          }
          bw.WriteInt16s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.UInt16: {
        Span<ushort> chunk = stackalloc ushort[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (ushort) values[offset + i];
          }
          bw.WriteUInt16s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.Int24: {
        Span<int> chunk = stackalloc int[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (int) values[offset + i];
          }
          bw.WriteInt24s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.UInt24: {
        Span<uint> chunk = stackalloc uint[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (uint) values[offset + i];
          }
          bw.WriteUInt24s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.Int32: {
        Span<int> chunk = stackalloc int[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (int) values[offset + i];
          }
          bw.WriteInt32s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.UInt32: {
        Span<uint> chunk = stackalloc uint[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (uint) values[offset + i];
          }
          bw.WriteUInt32s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.Int64: {
        Span<long> chunk = stackalloc long[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (long) values[offset + i];
          }
          bw.WriteInt64s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.UInt64: {
        Span<ulong> chunk = stackalloc ulong[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (ulong) values[offset + i];
          }
          bw.WriteUInt64s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.Double: {
        Span<double> chunk = stackalloc double[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = values[offset + i];
          }
          bw.WriteDoubles(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.ULeb128: {
        Span<ulong> chunk = stackalloc ulong[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (ulong) values[offset + i];
          }
          bw.WriteULeb128s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.SLeb128: {
        Span<long> chunk = stackalloc long[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (long) values[offset + i];
          }
          bw.WriteSLeb128s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.Vlq: {
        Span<ulong> chunk = stackalloc ulong[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (ulong) values[offset + i];
          }
          bw.WriteVlqs(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.ZigZag32: {
        Span<int> chunk = stackalloc int[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (int) values[offset + i];
          }
          bw.WriteZigZag32s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.ZigZag64: {
        Span<long> chunk = stackalloc long[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (long) values[offset + i];
          }
          bw.WriteZigZag64s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      default:
        throw new ArgumentOutOfRangeException(nameof(format), format, null);
    }
  }

  public static void WriteDoubles(
      this IBinaryWriter bw,
      ReadOnlySpan<double> values,
      NumberType format) {
    if (values.IsEmpty) {
      return;
    }

    if (format == NumberType.Double) {
      bw.WriteDoubles(values);
      return;
    }

    if (format == NumberType.Int64) {
      Span<long> chunk = stackalloc long[64];
      var offset = 0;
      while (offset < values.Length) {
        var batch = Math.Min(chunk.Length, values.Length - offset);
        for (var i = 0; i < batch; ++i) {
          chunk[i] = (long) values[offset + i];
        }
        bw.WriteInt64s(chunk.Slice(0, batch));
        offset += batch;
      }
      return;
    }

    if (format == NumberType.UInt64) {
      Span<ulong> chunk = stackalloc ulong[64];
      var offset = 0;
      while (offset < values.Length) {
        var batch = Math.Min(chunk.Length, values.Length - offset);
        for (var i = 0; i < batch; ++i) {
          chunk[i] = (ulong) values[offset + i];
        }
        bw.WriteUInt64s(chunk.Slice(0, batch));
        offset += batch;
      }
      return;
    }

    if (format == NumberType.Int32) {
      Span<int> chunk = stackalloc int[128];
      var offset = 0;
      while (offset < values.Length) {
        var batch = Math.Min(chunk.Length, values.Length - offset);
        for (var i = 0; i < batch; ++i) {
          chunk[i] = (int) values[offset + i];
        }
        bw.WriteInt32s(chunk.Slice(0, batch));
        offset += batch;
      }
      return;
    }

    if (format == NumberType.UInt32) {
      Span<uint> chunk = stackalloc uint[128];
      var offset = 0;
      while (offset < values.Length) {
        var batch = Math.Min(chunk.Length, values.Length - offset);
        for (var i = 0; i < batch; ++i) {
          chunk[i] = (uint) values[offset + i];
        }
        bw.WriteUInt32s(chunk.Slice(0, batch));
        offset += batch;
      }
      return;
    }

    switch (format) {
      case NumberType.ULeb128: {
        Span<ulong> chunk = stackalloc ulong[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (ulong) values[offset + i];
          }
          bw.WriteULeb128s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.SLeb128: {
        Span<long> chunk = stackalloc long[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (long) values[offset + i];
          }
          bw.WriteSLeb128s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.Vlq: {
        Span<ulong> chunk = stackalloc ulong[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (ulong) values[offset + i];
          }
          bw.WriteVlqs(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.ZigZag32: {
        Span<int> chunk = stackalloc int[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (int) values[offset + i];
          }
          bw.WriteZigZag32s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case NumberType.ZigZag64: {
        Span<long> chunk = stackalloc long[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = (long) values[offset + i];
          }
          bw.WriteZigZag64s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
    }

    Span<float> fChunk = stackalloc float[128];
    var fOffset = 0;
    while (fOffset < values.Length) {
      var batch = Math.Min(fChunk.Length, values.Length - fOffset);
      for (var i = 0; i < batch; ++i) {
        fChunk[i] = (float) values[fOffset + i];
      }
      bw.WriteSingles(fChunk.Slice(0, batch), format);
      fOffset += batch;
    }
  }

  public static void WriteBytes(
      this IBinaryWriter bw,
      ReadOnlySpan<byte> values,
      IntegerType format) {
    if (values.IsEmpty) {
      return;
    }

    if (format is IntegerType.Byte or IntegerType.SByte) {
      bw.WriteBytes(values);
      return;
    }

    Span<ulong> chunk = stackalloc ulong[64];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(chunk.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        chunk[i] = values[offset + i];
      }
      bw.WriteUInt64s(chunk.Slice(0, batch), format);
      offset += batch;
    }
  }

  public static void WriteSBytes(
      this IBinaryWriter bw,
      ReadOnlySpan<sbyte> values,
      IntegerType format) {
    if (values.IsEmpty) {
      return;
    }

    if (format is IntegerType.Byte or IntegerType.SByte) {
      bw.WriteSBytes(values);
      return;
    }

    Span<long> chunk = stackalloc long[64];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(chunk.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        chunk[i] = values[offset + i];
      }
      bw.WriteInt64s(chunk.Slice(0, batch), format);
      offset += batch;
    }
  }

  public static void WriteInt16s(
      this IBinaryWriter bw,
      ReadOnlySpan<short> values,
      IntegerType format) {
    if (values.IsEmpty) {
      return;
    }

    if (format is IntegerType.Int16 or IntegerType.UInt16) {
      bw.WriteInt16s(values);
      return;
    }

    Span<long> chunk = stackalloc long[64];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(chunk.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        chunk[i] = values[offset + i];
      }
      bw.WriteInt64s(chunk.Slice(0, batch), format);
      offset += batch;
    }
  }

  public static void WriteUInt16s(
      this IBinaryWriter bw,
      ReadOnlySpan<ushort> values,
      IntegerType format) {
    if (values.IsEmpty) {
      return;
    }

    if (format is IntegerType.UInt16 or IntegerType.Int16) {
      bw.WriteUInt16s(values);
      return;
    }

    Span<ulong> chunk = stackalloc ulong[64];
    var offset = 0;
    while (offset < values.Length) {
      var batch = Math.Min(chunk.Length, values.Length - offset);
      for (var i = 0; i < batch; ++i) {
        chunk[i] = values[offset + i];
      }
      bw.WriteUInt64s(chunk.Slice(0, batch), format);
      offset += batch;
    }
  }

  public static void WriteInt32s(
      this IBinaryWriter bw,
      ReadOnlySpan<int> values,
      IntegerType format) {
    if (values.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.Int32:
      case IntegerType.UInt32:
        bw.WriteInt32s(values);
        return;
      case IntegerType.Int24:
        bw.WriteInt24s(values);
        return;
      case IntegerType.UInt24:
        bw.WriteUInt24s(values.Cast<int, uint>());
        return;
      case IntegerType.Byte: {
        Span<byte> chunk = stackalloc byte[256];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((byte) values[offset + i]);
          }
          bw.WriteBytes(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.SByte: {
        Span<sbyte> chunk = stackalloc sbyte[256];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((sbyte) values[offset + i]);
          }
          bw.WriteSBytes(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.Int16: {
        Span<short> chunk = stackalloc short[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((short) values[offset + i]);
          }
          bw.WriteInt16s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.UInt16: {
        Span<ushort> chunk = stackalloc ushort[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((ushort) values[offset + i]);
          }
          bw.WriteUInt16s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      default: {
        Span<long> chunk = stackalloc long[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = values[offset + i];
          }
          bw.WriteInt64s(chunk.Slice(0, batch), format);
          offset += batch;
        }
        return;
      }
    }
  }

  public static void WriteUInt32s(
      this IBinaryWriter bw,
      ReadOnlySpan<uint> values,
      IntegerType format) {
    if (values.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.UInt32:
      case IntegerType.Int32:
        bw.WriteUInt32s(values);
        return;
      case IntegerType.UInt24:
        bw.WriteUInt24s(values);
        return;
      case IntegerType.Int24:
        bw.WriteInt24s(values.Cast<uint, int>());
        return;
      case IntegerType.Byte: {
        Span<byte> chunk = stackalloc byte[256];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((byte) values[offset + i]);
          }
          bw.WriteBytes(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.SByte: {
        Span<sbyte> chunk = stackalloc sbyte[256];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((sbyte) values[offset + i]);
          }
          bw.WriteSBytes(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.Int16: {
        Span<short> chunk = stackalloc short[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((short) values[offset + i]);
          }
          bw.WriteInt16s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.UInt16: {
        Span<ushort> chunk = stackalloc ushort[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((ushort) values[offset + i]);
          }
          bw.WriteUInt16s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      default: {
        Span<ulong> chunk = stackalloc ulong[64];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = values[offset + i];
          }
          bw.WriteUInt64s(chunk.Slice(0, batch), format);
          offset += batch;
        }
        return;
      }
    }
  }

  public static void WriteInt64s(
      this IBinaryWriter bw,
      ReadOnlySpan<long> values,
      IntegerType format) {
    if (values.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.Int64:
      case IntegerType.UInt64:
        bw.WriteInt64s(values);
        return;
      case IntegerType.Byte: {
        Span<byte> chunk = stackalloc byte[256];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((byte) values[offset + i]);
          }
          bw.WriteBytes(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.SByte: {
        Span<sbyte> chunk = stackalloc sbyte[256];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((sbyte) values[offset + i]);
          }
          bw.WriteSBytes(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.Int16: {
        Span<short> chunk = stackalloc short[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((short) values[offset + i]);
          }
          bw.WriteInt16s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.UInt16: {
        Span<ushort> chunk = stackalloc ushort[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((ushort) values[offset + i]);
          }
          bw.WriteUInt16s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.Int24: {
        Span<int> chunk = stackalloc int[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((int) values[offset + i]);
          }
          bw.WriteInt24s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.UInt24: {
        Span<uint> chunk = stackalloc uint[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((uint) values[offset + i]);
          }
          bw.WriteUInt24s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.Int32: {
        Span<int> chunk = stackalloc int[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((int) values[offset + i]);
          }
          bw.WriteInt32s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.UInt32: {
        Span<uint> chunk = stackalloc uint[128];
        var offset = 0;
        while (offset < values.Length) {
          var batch = Math.Min(chunk.Length, values.Length - offset);
          for (var i = 0; i < batch; ++i) {
            chunk[i] = unchecked((uint) values[offset + i]);
          }
          bw.WriteUInt32s(chunk.Slice(0, batch));
          offset += batch;
        }
        return;
      }
      case IntegerType.ULeb128:
        foreach (var v in values) {
          bw.WriteULeb128(unchecked((ulong) v));
        }
        return;
      case IntegerType.SLeb128:
        bw.WriteSLeb128s(values);
        return;
      case IntegerType.Vlq:
        foreach (var v in values) {
          bw.WriteVlq(unchecked((ulong) v));
        }
        return;
      case IntegerType.ZigZag32:
        foreach (var v in values) {
          bw.WriteZigZag32(unchecked((int) v));
        }
        return;
      case IntegerType.ZigZag64:
        bw.WriteZigZag64s(values);
        return;
      default:
        throw new ArgumentOutOfRangeException(nameof(format), format, null);
    }
  }

  public static void WriteUInt64s(
      this IBinaryWriter bw,
      ReadOnlySpan<ulong> values,
      IntegerType format) {
    if (values.IsEmpty) {
      return;
    }

    switch (format) {
      case IntegerType.UInt64:
      case IntegerType.Int64:
        bw.WriteUInt64s(values);
        return;
      case IntegerType.ULeb128:
        bw.WriteULeb128s(values);
        return;
      case IntegerType.Vlq:
        bw.WriteVlqs(values);
        return;
      default:
        bw.WriteInt64s(values.Cast<ulong, long>(), format);
        return;
    }
  }
}

