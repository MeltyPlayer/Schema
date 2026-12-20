#if NET8_0_OR_GREATER
using System;
using System.Buffers;
using System.Runtime.CompilerServices;

namespace schema.binary;

public static class SchemaSerializer {
  private const int MAX_THREAD_LOCAL_WRITER_BYTES_ = 1024 * 1024;

  [ThreadStatic]
  private static PooledByteBufferWriter? t_cachedToArrayWriter;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static bool TryDeserializeFast<T>(
      ReadOnlySpan<byte> data,
      out T value,
      Endianness? endianness = null)
      where T : ISchemaSpanFastReadable<T> {
    var sr = new SchemaSpanReader(data, endianness);
    return T.TryReadFast(ref sr, out value);
  }

  public static T Deserialize<T>(
      ReadOnlySpan<byte> data,
      Endianness? endianness = null)
      where T : IBinaryDeserializable, new() {
    var value = new T();
    if (value is ISchemaSpanFastMutableReadable fast) {
      var sr = new SchemaSpanReader(data, endianness);
      if (fast.TryReadFast(ref sr)) {
        if (typeof(T).IsValueType) {
          value = (T) fast;
        }
        return value;
      }
      value = new T();
    }

    DeserializeViaReader_(data, value, endianness);
    return value;
  }

  public static T Deserialize<T>(
      ReadOnlyMemory<byte> data,
      Endianness? endianness = null)
      where T : IBinaryDeserializable, new() {
    var value = new T();
    if (value is ISchemaSpanFastMutableReadable fast) {
      var sr = new SchemaSpanReader(data.Span, endianness);
      if (fast.TryReadFast(ref sr)) {
        if (typeof(T).IsValueType) {
          value = (T) fast;
        }
        return value;
      }
      value = new T();
    }

    DeserializeViaReader_(data, value, endianness);
    return value;
  }

  public static void DeserializeInto<T>(
      ReadOnlySpan<byte> data,
      T target,
      Endianness? endianness = null)
      where T : class, IBinaryDeserializable {
    ArgumentNullException.ThrowIfNull(target);
    if (target is ISchemaSpanFastMutableReadable fast) {
      var sr = new SchemaSpanReader(data, endianness);
      if (fast.TryReadFast(ref sr)) {
        return;
      }
    }

    DeserializeViaReader_(data, target, endianness);
  }

  public static void DeserializeInto<T>(
      ReadOnlyMemory<byte> data,
      T target,
      Endianness? endianness = null)
      where T : class, IBinaryDeserializable {
    ArgumentNullException.ThrowIfNull(target);
    if (target is ISchemaSpanFastMutableReadable fast) {
      var sr = new SchemaSpanReader(data.Span, endianness);
      if (fast.TryReadFast(ref sr)) {
        return;
      }
    }

    DeserializeViaReader_(data, target, endianness);
  }

  private static void DeserializeViaReader_(
      ReadOnlySpan<byte> data,
      IBinaryDeserializable target,
      Endianness? endianness) {
    if (data.IsEmpty) {
      using var emptyReader = endianness is { } e0
          ? new SchemaBinaryReader(Array.Empty<byte>(), e0)
          : new SchemaBinaryReader(Array.Empty<byte>());
      target.Read(emptyReader);
      return;
    }

    var rented = ArrayPool<byte>.Shared.Rent(data.Length);
    try {
      data.CopyTo(rented);
      var mem = new ReadOnlyMemory<byte>(rented, 0, data.Length);
      using var br = endianness is { } e
          ? new SchemaBinaryReader(mem, e)
          : new SchemaBinaryReader(mem);
      target.Read(br);
    } finally {
      ArrayPool<byte>.Shared.Return(rented);
    }
  }

  private static void DeserializeViaReader_(
      ReadOnlyMemory<byte> data,
      IBinaryDeserializable target,
      Endianness? endianness) {
    using var br = endianness is { } e
        ? new SchemaBinaryReader(data, e)
        : new SchemaBinaryReader(data);
    target.Read(br);
  }

  public static void Serialize<T>(
      T value,
      IBufferWriter<byte> destination,
      Endianness? endianness = null)
      where T : IBinarySerializable {
    ArgumentNullException.ThrowIfNull(destination);
    if (value is ISchemaSpanFastWritable fast) {
      var hint = fast.FastStaticByteSize ?? 256;
      var sw = new SchemaSpanWriter(destination, endianness, hint);
      fast.WriteFast(ref sw);
      sw.Flush();
      return;
    }

    using var bw = endianness is { } e
        ? new SchemaBinaryWriter(e)
        : new SchemaBinaryWriter();
    value.Write(bw);
    bw.CompleteAndCopyTo(destination);
  }

  public static bool TrySerializeFast<T>(
      T value,
      Span<byte> destination,
      out int bytesWritten,
      Endianness? endianness = null)
      where T : ISchemaSpanFastWritable {
    if (value.FastStaticByteSize is { } staticSize &&
        destination.Length < staticSize) {
      bytesWritten = 0;
      return false;
    }

    try {
      var sw = new SchemaSpanWriter(destination, endianness);
      value.WriteFast(ref sw);
      bytesWritten = sw.BytesWritten;
      return true;
    } catch (SpanDestinationTooSmallException) {
      bytesWritten = 0;
      return false;
    }
  }

  public static byte[] ToArray<T>(
      T value,
      Endianness? endianness = null)
      where T : IBinarySerializable {
    if (value is ISchemaSpanFastWritable fast) {
      if (fast.FastStaticByteSize is { } staticSize) {
        if (staticSize == 0) {
          return Array.Empty<byte>();
        }
        var bytes = GC.AllocateUninitializedArray<byte>(staticSize);
        var sw = new SchemaSpanWriter(bytes, endianness);
        fast.WriteFast(ref sw);
        return bytes;
      }

      var pooled = t_cachedToArrayWriter;
      t_cachedToArrayWriter = null;
      pooled ??= new PooledByteBufferWriter(256);
      try {
        var pooledWriter = new SchemaSpanWriter(pooled, endianness);
        fast.WriteFast(ref pooledWriter);
        pooledWriter.Flush();
        return pooled.WrittenSpan.ToArray();
      } finally {
        pooled.Reset();
        if (pooled.Buffer.Length <= MAX_THREAD_LOCAL_WRITER_BYTES_ &&
            t_cachedToArrayWriter == null) {
          t_cachedToArrayWriter = pooled;
        } else {
          pooled.Dispose();
        }
      }
    }

    using var bw = endianness is { } e
        ? new SchemaBinaryWriter(e)
        : new SchemaBinaryWriter();
    value.Write(bw);
    return bw.ToArray();
  }
}
#endif
