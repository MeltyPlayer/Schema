#if NET8_0_OR_GREATER
using System;
using System.Buffers;
using System.IO;
using System.Runtime.CompilerServices;

namespace schema.binary;

public static class SchemaSerializer {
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
    if (!typeof(T).IsValueType && value is ISchemaSpanFastMutableReadable fast) {
      var sr = new SchemaSpanReader(data, endianness);
      if (fast.TryReadFast(ref sr)) {
        return value;
      }
      value = new T();
    }

    var array = data.ToArray();
    using var br = endianness is { } e
        ? new SchemaBinaryReader(array, e)
        : new SchemaBinaryReader(array);
    value.Read(br);
    return value;
  }

  public static T Deserialize<T>(
      ReadOnlyMemory<byte> data,
      Endianness? endianness = null)
      where T : IBinaryDeserializable, new() {
    var value = new T();
    if (!typeof(T).IsValueType && value is ISchemaSpanFastMutableReadable fast) {
      var sr = new SchemaSpanReader(data.Span, endianness);
      if (fast.TryReadFast(ref sr)) {
        return value;
      }
      value = new T();
    }

    using var br = endianness is { } e
        ? new SchemaBinaryReader(data, e)
        : new SchemaBinaryReader(data);
    value.Read(br);
    return value;
  }

  public static void Serialize<T>(
      T value,
      IBufferWriter<byte> destination,
      Endianness? endianness = null)
      where T : IBinarySerializable {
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
    using (var ms = new MemoryStream()) {
      bw.CompleteAndCopyTo(ms);
      if (ms.TryGetBuffer(out var seg)) {
        destination.Write(seg.AsSpan());
      } else {
        destination.Write(ms.ToArray());
      }
    }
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

    var sw = new SchemaSpanWriter(destination, endianness);
    value.WriteFast(ref sw);
    bytesWritten = sw.BytesWritten;
    return true;
  }

  public static byte[] ToArray<T>(
      T value,
      Endianness? endianness = null)
      where T : IBinarySerializable {
    if (value is ISchemaSpanFastWritable fast) {
      if (fast.FastStaticByteSize is { } staticSize) {
        var bytes = GC.AllocateUninitializedArray<byte>(staticSize);
        var sw = new SchemaSpanWriter(bytes, endianness);
        fast.WriteFast(ref sw);
        return bytes;
      }

      using var pooled = new PooledByteBufferWriter();
      var pooledWriter = new SchemaSpanWriter(pooled, endianness);
      fast.WriteFast(ref pooledWriter);
      pooledWriter.Flush();
      return pooled.WrittenSpan.ToArray();
    }

    using var bw = endianness is { } e
        ? new SchemaBinaryWriter(e)
        : new SchemaBinaryWriter();
    value.Write(bw);
    using var ms = new MemoryStream();
    bw.CompleteAndCopyTo(ms);
    return ms.ToArray();
  }
}
#endif
