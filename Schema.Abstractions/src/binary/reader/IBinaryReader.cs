using System;
using System.IO;
using System.Text;

using schema.binary.attributes;
using schema.util.streams;


namespace schema.binary;

public interface IBinaryReader
    : IDataReader,
      IEndiannessStack,
      IBasePositionScopeStack,
      IProvidedStack,
      IReadableStream {
  void Close();

  void AssertPosition(long expectedPosition);
  void AssertNotEof();
  long GetAbsolutePosition();

  bool TryGetShared<T>(long absolutePosition, out T? value) where T : class;
  void SetShared<T>(long absolutePosition, T value) where T : class;

  Endianness ReadBom(ushort bigEndianBom = 0xFEFF);
  void AssertBom(Endianness expectedValue, ushort bigEndianBom = 0xFEFF);
  ushort ReadBomUInt16(ushort bigEndianBom = 0xFEFF);
  void AssertBomUInt16(ushort expectedValue, ushort bigEndianBom = 0xFEFF);

  SchemaValidationOptions ValidationOptions { get; }

  void Align(uint amt);
  void Align(uint amt, byte fillByte);
  void SkipPadding(long count, byte fillByte = 0);

  void ScopedRead(long len, Action scopedRead);
  T ScopedRead<T>(long len, Func<T> scopedRead);

  void ScopedRead(Stream transformedStream, Action scopedRead);
  T ScopedRead<T>(Stream transformedStream, Func<T> scopedRead);

  void ScopedRead(BinaryTransformHandler transform, Action scopedRead);
  T ScopedRead<T>(BinaryTransformHandler transform, Func<T> scopedRead);

  void BeginTransformRead(BinaryTransformHandler transform);
  void EndTransformRead();

  void ScopedReadAt(long position, Action scopedRead);
  void ScopedReadAt(long position, long len, Action scopedRead);

  T ScopedReadAt<T>(long position, Func<T> scopedRead);
  T ScopedReadAt<T>(long position, long len, Func<T> scopedRead);

  long BeginScopedRead(long len);
  void EndScopedRead();

  void FillBuffer(Span<byte> data, int stride);

  new byte ReadByte();

  void AssertBytes(ReadOnlySpan<byte> expectedBytes);

  byte[] ReadBytes(long count);
  void ReadBytes(Span<byte> dst);

  sbyte[] ReadSBytes(long count);
  void ReadSBytes(Span<sbyte> dst);

  short[] ReadInt16s(long count);
  void ReadInt16s(Span<short> dst);

  ushort[] ReadUInt16s(long count);
  void ReadUInt16s(Span<ushort> dst);

  void AssertInt24(int expectedValue);
  int ReadInt24();
  int[] ReadInt24s(long count);
  void ReadInt24s(Span<int> dst);

  void AssertUInt24(uint expectedValue);
  uint ReadUInt24();
  uint[] ReadUInt24s(long count);
  void ReadUInt24s(Span<uint> dst);

  int[] ReadInt32s(long count);
  void ReadInt32s(Span<int> dst);

  uint[] ReadUInt32s(long count);
  void ReadUInt32s(Span<uint> dst);

  long[] ReadInt64s(long count);
  void ReadInt64s(Span<long> dst);

  ulong[] ReadUInt64s(long count);
  void ReadUInt64s(Span<ulong> dst);

  void AssertULeb128(ulong expectedValue);
  ulong ReadULeb128();
  ulong[] ReadULeb128s(long count);
  void ReadULeb128s(Span<ulong> dst);

  void AssertSLeb128(long expectedValue);
  long ReadSLeb128();
  long[] ReadSLeb128s(long count);
  void ReadSLeb128s(Span<long> dst);

  void AssertVlq(ulong expectedValue);
  ulong ReadVlq();
  ulong[] ReadVlqs(long count);
  void ReadVlqs(Span<ulong> dst);

  void AssertZigZag32(int expectedValue);
  int ReadZigZag32();
  int[] ReadZigZag32s(long count);
  void ReadZigZag32s(Span<int> dst);

  void AssertZigZag64(long expectedValue);
  long ReadZigZag64();
  long[] ReadZigZag64s(long count);
  void ReadZigZag64s(Span<long> dst);

  long ReadInt64(IntegerType integerType);
  void AssertInt64(IntegerType integerType, long expectedValue);
  ulong ReadUInt64(IntegerType integerType);
  void AssertUInt64(IntegerType integerType, ulong expectedValue);

  void AssertDecimal(decimal expectedValue);
  decimal ReadDecimal();
  decimal[] ReadDecimals(long count);
  void ReadDecimals(Span<decimal> dst);

  void AssertHalf(float expectedValue);
  float ReadHalf();
  float[] ReadHalves(long count);
  void ReadHalves(Span<float> dst);

  float[] ReadSingles(long count);
  void ReadSingles(Span<float> dst);

  double[] ReadDoubles(long count);
  void ReadDoubles(Span<double> dst);

  void AssertSNorm8(float expectedValue);
  float ReadSNorm8();
  float[] ReadSNorm8s(long count);
  void ReadSNorm8s(Span<float> dst);

  void AssertUNorm8(float expectedValue);
  float ReadUNorm8();
  float[] ReadUNorm8s(long count);
  void ReadUNorm8s(Span<float> dst);

  void AssertSNorm16(float expectedValue);
  float ReadSNorm16();
  float[] ReadSNorm16s(long count);
  void ReadSNorm16s(Span<float> dst);

  void AssertUNorm16(float expectedValue);
  float ReadUNorm16();
  float[] ReadUNorm16s(long count);
  void ReadUNorm16s(Span<float> dst);

  void AssertChar(TextEncoding encodingType, char expectedValue);
  char ReadChar(TextEncoding encodingType);
  char[] ReadChars(TextEncoding encodingType, long count);
  void ReadChars(TextEncoding encodingType, Span<char> dst);

  void AssertChar(Encoding encoding, char expectedValue);
  char ReadChar(Encoding encoding);
  char[] ReadChars(Encoding encoding, long count);
  void ReadChars(Encoding encoding, Span<char> dst);

  string ReadUpTo(char endToken);
  string ReadUpTo(TextEncoding encodingType, char endToken);
  string ReadUpTo(Encoding encoding, char endToken);

  string ReadUpTo(ReadOnlySpan<string> endTokens);

  string ReadUpTo(TextEncoding encodingType,
                  ReadOnlySpan<string> endTokens);

  string ReadUpTo(Encoding encoding, ReadOnlySpan<string> endTokens);

  string ReadLine(TextEncoding encodingType);
  string ReadLine(Encoding encoding);

  void AssertString(string expectedValue);
  void AssertString(ReadOnlySpan<char> expectedValue);

  void AssertString(TextEncoding encodingType, string expectedValue);
  void AssertString(TextEncoding encodingType, ReadOnlySpan<char> expectedValue);
  string ReadString(TextEncoding encodingType, long charCount);

  void AssertString(Encoding encoding, string expectedValue);
  void AssertString(Encoding encoding, ReadOnlySpan<char> expectedValue);
  string ReadString(Encoding encoding, long charCount);

  string ReadStringWithExactCharCount(
      long charCount,
      char padChar,
      bool trimPadding = true);
  string ReadStringWithExactCharCount(
      TextEncoding encodingType,
      long charCount,
      char padChar,
      bool trimPadding = true);
  string ReadStringWithExactCharCount(
      Encoding encoding,
      long charCount,
      char padChar,
      bool trimPadding = true);

  void AssertStringWithExactByteCount(
      long byteCount,
      string expectedValue,
      char padChar = '\0',
      bool trimPadding = true);
  void AssertStringWithExactByteCount(
      long byteCount,
      ReadOnlySpan<char> expectedValue,
      char padChar = '\0',
      bool trimPadding = true);
  void AssertStringWithExactByteCount(
      TextEncoding encodingType,
      long byteCount,
      string expectedValue,
      char padChar = '\0',
      bool trimPadding = true);
  void AssertStringWithExactByteCount(
      TextEncoding encodingType,
      long byteCount,
      ReadOnlySpan<char> expectedValue,
      char padChar = '\0',
      bool trimPadding = true);
  void AssertStringWithExactByteCount(
      Encoding encoding,
      long byteCount,
      string expectedValue,
      char padChar = '\0',
      bool trimPadding = true);
  void AssertStringWithExactByteCount(
      Encoding encoding,
      long byteCount,
      ReadOnlySpan<char> expectedValue,
      char padChar = '\0',
      bool trimPadding = true);

  string ReadStringWithExactByteCount(
      long byteCount,
      char padChar = '\0',
      bool trimPadding = true);
  string ReadStringWithExactByteCount(
      TextEncoding encodingType,
      long byteCount,
      char padChar = '\0',
      bool trimPadding = true);
  string ReadStringWithExactByteCount(
      Encoding encoding,
      long byteCount,
      char padChar = '\0',
      bool trimPadding = true);

  float ReadFixedPoint(
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType);
  double ReadFixedPointDouble(
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType);

  void AssertNullTerminatedString(string expectedValue);
  void AssertNullTerminatedString(ReadOnlySpan<char> expectedValue);
  string ReadNullTerminatedString();

  void AssertNullTerminatedString(
      TextEncoding encodingType,
      string expectedValue);
  void AssertNullTerminatedString(
      TextEncoding encodingType,
      ReadOnlySpan<char> expectedValue);
  string ReadNullTerminatedString(TextEncoding encodingType);

  void AssertNullTerminatedString(Encoding encoding, string expectedValue);
  void AssertNullTerminatedString(Encoding encoding, ReadOnlySpan<char> expectedValue);
  string ReadNullTerminatedString(Encoding encoding);

  T ReadNew<T>() where T : IBinaryDeserializable, new();
  bool TryReadNew<T>(out T? value) where T : IBinaryDeserializable, new();
  T[] ReadNews<T>(int length) where T : IBinaryDeserializable, new();
  void ReadNews<T>(Span<T> dst) where T : IBinaryDeserializable, new();

  bool TryReadByte(out byte value);
  bool TryReadSByte(out sbyte value);
  bool TryReadInt16(out short value);
  bool TryReadUInt16(out ushort value);
  bool TryReadInt24(out int value);
  bool TryReadUInt24(out uint value);
  bool TryReadInt32(out int value);
  bool TryReadUInt32(out uint value);
  bool TryReadInt64(out long value);
  bool TryReadUInt64(out ulong value);
  bool TryReadHalf(out float value);
  bool TryReadSingle(out float value);
  bool TryReadDouble(out double value);
  bool TryReadULeb128(out ulong value);
  bool TryReadSLeb128(out long value);
  bool TryReadVlq(out ulong value);
  bool TryReadZigZag32(out int value);
  bool TryReadZigZag64(out long value);
  bool TryReadDecimal(out decimal value);
  bool TryReadUNorm8(out float value);
  bool TryReadSNorm8(out float value);
  bool TryReadUNorm16(out float value);
  bool TryReadSNorm16(out float value);
  bool TryReadBytes(Span<byte> dst);

  byte PeekByte();
  sbyte PeekSByte();
  short PeekInt16();
  ushort PeekUInt16();
  int PeekInt24();
  uint PeekUInt24();
  int PeekInt32();
  uint PeekUInt32();
  long PeekInt64();
  ulong PeekUInt64();
  float PeekHalf();
  float PeekSingle();
  double PeekDouble();
  ulong PeekULeb128();
  long PeekSLeb128();
  ulong PeekVlq();
  int PeekZigZag32();
  long PeekZigZag64();
  decimal PeekDecimal();
  float PeekUNorm8();
  float PeekSNorm8();
  float PeekUNorm16();
  float PeekSNorm16();
  void PeekBytes(Span<byte> dst);

  bool TryPeekByte(out byte value);
  bool TryPeekSByte(out sbyte value);
  bool TryPeekInt16(out short value);
  bool TryPeekUInt16(out ushort value);
  bool TryPeekInt24(out int value);
  bool TryPeekUInt24(out uint value);
  bool TryPeekInt32(out int value);
  bool TryPeekUInt32(out uint value);
  bool TryPeekInt64(out long value);
  bool TryPeekUInt64(out ulong value);
  bool TryPeekHalf(out float value);
  bool TryPeekSingle(out float value);
  bool TryPeekDouble(out double value);
  bool TryPeekULeb128(out ulong value);
  bool TryPeekSLeb128(out long value);
  bool TryPeekVlq(out ulong value);
  bool TryPeekZigZag32(out int value);
  bool TryPeekZigZag64(out long value);
  bool TryPeekDecimal(out decimal value);
  bool TryPeekUNorm8(out float value);
  bool TryPeekSNorm8(out float value);
  bool TryPeekUNorm16(out float value);
  bool TryPeekSNorm16(out float value);
  bool TryPeekBytes(Span<byte> dst);
}