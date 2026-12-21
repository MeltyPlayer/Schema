using System;
using System.Buffers;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

using CommunityToolkit.HighPerformance;

using schema.binary;
using schema.util.asserts;
using schema.util.streams;


namespace schema.testing;

public class SchemaMemoryStream(MemoryStream impl)
    : ISeekableReadableStream, ISeekableWritableStream {
  public static SchemaMemoryStream From<T>(T[] src) where T : unmanaged
    => From((ReadOnlySpan<T>) src);

  public static unsafe SchemaMemoryStream From<T>(ReadOnlySpan<T> src)
      where T : unmanaged {
    var size = sizeof(T);
    var data = new byte[size * src.Length];
    src.AsBytes().CopyTo(data);

    var ms = new MemoryStream(data);
    return new SchemaMemoryStream(ms);
  }

  public static SchemaMemoryStream From(string src)
    => From(src, Encoding.ASCII);

  public static SchemaMemoryStream From(string src, Encoding encoding) {
    var ms = new MemoryStream(encoding.GetBytes(src));
    return new SchemaMemoryStream(ms);
  }

  public IBinaryReader GetBinaryReader()
    => new SchemaBinaryReader(this, this.Endianness);

  public void Dispose() {
    impl.Dispose();
    GC.SuppressFinalize(this);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public byte ReadByte() {
    var value = impl.ReadByte();
    Asserts.False(value == -1);
    return (byte) value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadIntoBuffer(Span<byte> dst) {
#if NET7_0_OR_GREATER
    impl.ReadExactly(dst);
#else
    var totalRead = 0;
    while (totalRead < dst.Length) {
      var bytesRead = this.TryToReadIntoBuffer(dst.Slice(totalRead));
      if (bytesRead == 0) {
        throw new EndOfStreamException();
      }
      totalRead += bytesRead;
    }
#endif
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int TryToReadIntoBuffer(Span<byte> dst) {
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
    return impl.Read(dst);
#else
    var rented = ArrayPool<byte>.Shared.Rent(dst.Length);
    try {
      var read = impl.Read(rented, 0, dst.Length);
      if (read > 0) {
        rented.AsSpan(0, read).CopyTo(dst);
      }
      return read;
    } finally {
      ArrayPool<byte>.Shared.Return(rented);
    }
#endif
  }

  public long Position {
    get => impl.Position;
    set => impl.Position = value;
  }

  public long Length => impl.Length;

  public void WriteByte(byte b) => impl.WriteByte(b);

  public void Write(ReadOnlySpan<byte> src) {
#if NETSTANDARD2_1_OR_GREATER || NETCOREAPP2_1_OR_GREATER
    impl.Write(src);
#else
    var rented = ArrayPool<byte>.Shared.Rent(src.Length);
    try {
      src.CopyTo(rented);
      impl.Write(rented, 0, src.Length);
    } finally {
      ArrayPool<byte>.Shared.Return(rented);
    }
#endif
  }

  public void Write(IReadableStream readableStream)
    => readableStream.CopyTo(impl);

  public Endianness Endianness => EndiannessUtil.SystemEndianness;
}

