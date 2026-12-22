using System;
using System.IO;
using System.Threading.Tasks;

using schema.util.asserts;


namespace schema.binary.testing;

public static class BinarySchemaAssert {
  public static async Task<byte[]> GetEndianBinaryWriterBytes(
      SchemaBinaryWriter bw) {
    var outputStream = new MemoryStream();
    await bw.CompleteAndCopyToAsync(outputStream);
    return outputStream.ToArray();
  }

  public static Task<T> WritesAndReadsIdentically<T>(
      T value,
      Endianness endianess = Endianness.LittleEndian,
      bool assertExactLength = true)
      where T : IBinaryConvertible, new()
    => WritesAndReadsIdenticallyCore_(
        value,
        endianess,
        static br => {
          var instance = new T();
          instance.Read(br);
          return instance;
        },
        assertExactLength);

#if NET5_0_OR_GREATER
  [System.Diagnostics.CodeAnalysis.RequiresDynamicCode(
      "Uses Activator.CreateInstance to construct runtime IBinaryConvertible instances.")]
  [System.Diagnostics.CodeAnalysis.RequiresUnreferencedCode(
      "Uses Activator.CreateInstance to construct runtime IBinaryConvertible instances.")]
#endif
  public static Task WritesAllAndReadsIdentically(
      Endianness endianness,
      params IBinaryConvertible[] values)
    => WritesAllAndReadsIdentically(endianness, true, values);

#if NET5_0_OR_GREATER
  [System.Diagnostics.CodeAnalysis.RequiresDynamicCode(
      "Uses Activator.CreateInstance to construct runtime IBinaryConvertible instances.")]
  [System.Diagnostics.CodeAnalysis.RequiresUnreferencedCode(
      "Uses Activator.CreateInstance to construct runtime IBinaryConvertible instances.")]
#endif
  public static async Task WritesAllAndReadsIdentically(
      Endianness endianness,
      bool assertExactLength,
      params IBinaryConvertible[] values) {
    foreach (var value in values) {
      await WritesAndReadsIdenticallyCore_(
          value,
          endianness,
          br => {
            var instance = (IBinaryConvertible) Activator.CreateInstance(
                value.GetType())!;
            instance.Read(br);
            return instance;
          },
          assertExactLength);
    }
  }

  public static Task<T> ReadsAndWritesIdentically<T>(
      IBinaryReader br,
      bool assertExactLength = true)
      where T : IBinaryConvertible, new()
    => ReadsAndWritesIdentically(br, new T(), assertExactLength);

  public static Task<T> ReadsAndWritesIdentically<T>(
      IBinaryReader br,
      T instance,
      bool assertExactLength = true)
      where T : IBinaryConvertible
    => ReadsAndWritesIdenticallyCore_(
        br,
        reader => {
          instance.Read(reader);
          return instance;
        },
        assertExactLength);

#if NET7_0_OR_GREATER
  public static Task<T> WritesAndReadsIdenticallyNew<T>(
      T value,
      Endianness endianess = Endianness.LittleEndian,
      bool assertExactLength = true)
      where T : IBinaryConvertible<T>
    => WritesAndReadsIdenticallyCore_(value, endianess, T.ReadNew, assertExactLength);

  public static Task<T> ReadsAndWritesIdenticallyNew<T>(
      IBinaryReader br,
      bool assertExactLength = true)
      where T : IBinaryConvertible<T>
    => ReadsAndWritesIdenticallyCore_(br, T.ReadNew, assertExactLength);
#endif

  private static async Task<T> WritesAndReadsIdenticallyCore_<T>(
      T value,
      Endianness endianness,
      Func<IBinaryReader, T> readFunc,
      bool assertExactLength)
      where T : IBinarySerializable {
    using var bw = new SchemaBinaryWriter(endianness);
    value.Write(bw);

    var actualBytes = await GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(actualBytes, endianness);
    return await ReadsAndWritesIdenticallyCore_(br, readFunc, assertExactLength);
  }

  private static async Task<T> ReadsAndWritesIdenticallyCore_<T>(
      IBinaryReader br,
      Func<IBinaryReader, T> readFunc,
      bool assertExactLength)
      where T : IBinarySerializable {
    var readerStartPos = br.Position;
    var instance = readFunc(br);

    var expectedReadLength = br.Position - readerStartPos;

    br.Position = readerStartPos;
    var expectedBytes = br.ReadBytes(expectedReadLength);

    using var bw = new SchemaBinaryWriter(br.Endianness);
    instance.Write(bw);

    var actualBytes = await GetEndianBinaryWriterBytes(bw);

    if (assertExactLength) {
      Asserts.Equal(expectedReadLength, actualBytes.Length);
      Asserts.Equal(expectedBytes, actualBytes);
    } else {
      var commonLength = Math.Min(expectedBytes.Length, actualBytes.Length);
      Asserts.Equal<byte>(
          expectedBytes.AsSpan(0, commonLength),
          actualBytes.AsSpan(0, commonLength));
    }

    return instance;
  }
}

