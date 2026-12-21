using System;
using System.IO;
using System.Text;

using schema.binary.attributes;


namespace schema.binary;

public delegate long ComputedFixupHandler(ReadOnlySpan<byte> bytes);

public interface IBinaryWriter
    : IDataWriter, IEndiannessStack, IBasePositionScopeStack, IProvidedStack {
  void Align(uint amt);
  void Align(uint amt, byte fillByte);
  void WriteZeros(uint count);
  void WriteRepeated(byte value, uint count);

  void WriteBytes(ReadOnlySpan<byte> values);
  void WriteBytesAndFlip(ReadOnlySpan<byte> values, int stride);

  void WriteSBytes(ReadOnlySpan<sbyte> values);

  void WriteInt16s(ReadOnlySpan<short> values);

  void WriteUInt16s(ReadOnlySpan<ushort> values);

  void WriteInt24(int value);
  void WriteInt24s(ReadOnlySpan<int> values);

  void WriteUInt24(uint value);
  void WriteUInt24s(ReadOnlySpan<uint> values);

  void WriteInt32s(ReadOnlySpan<int> values);

  void WriteUInt32s(ReadOnlySpan<uint> values);

  void WriteInt64s(ReadOnlySpan<long> values);

  void WriteUInt64s(ReadOnlySpan<ulong> values);

  void WriteULeb128(ulong value);
  void WriteULeb128s(ReadOnlySpan<ulong> values);

  void WriteSLeb128(long value);
  void WriteSLeb128s(ReadOnlySpan<long> values);

  void WriteVlq(ulong value);
  void WriteVlqs(ReadOnlySpan<ulong> values);

  void WriteZigZag32(int value);
  void WriteZigZag32s(ReadOnlySpan<int> values);

  void WriteZigZag64(long value);
  void WriteZigZag64s(ReadOnlySpan<long> values);

  void WriteInt64(IntegerType integerType, long value);
  void WriteUInt64(IntegerType integerType, ulong value);

  void WriteDecimal(decimal value);
  void WriteDecimals(ReadOnlySpan<decimal> values);

  void WriteHalf(float value);
  void WriteHalves(ReadOnlySpan<float> values);

  void WriteSingles(ReadOnlySpan<float> values);

  void WriteDoubles(ReadOnlySpan<double> values);

  void WriteUNorm8(float value);
  void WriteUNorm8s(ReadOnlySpan<float> values);

  void WriteSNorm8(float value);
  void WriteSNorm8s(ReadOnlySpan<float> values);

  void WriteUNorm16(float value);
  void WriteUNorm16s(ReadOnlySpan<float> values);

  void WriteSNorm16(float value);
  void WriteSNorm16s(ReadOnlySpan<float> values);

  void WriteChar(TextEncoding encodingType, char value);
  void WriteChars(TextEncoding encodingType, ReadOnlySpan<char> values);
  void WriteChar(Encoding encoding, char value);
  void WriteChars(Encoding encoding, ReadOnlySpan<char> values);

  void WriteString(ReadOnlySpan<char> values);
  void WriteString(TextEncoding encodingType, string value);
  void WriteString(TextEncoding encodingType, ReadOnlySpan<char> values);
  void WriteString(Encoding encoding, string value);
  void WriteString(Encoding encoding, ReadOnlySpan<char> values);

  void WriteNullTerminatedString(string value);
  void WriteNullTerminatedString(ReadOnlySpan<char> values);
  void WriteNullTerminatedString(TextEncoding encodingType, string value);
  void WriteNullTerminatedString(TextEncoding encodingType, ReadOnlySpan<char> values);
  void WriteNullTerminatedString(Encoding encoding, string value);
  void WriteNullTerminatedString(Encoding encoding, ReadOnlySpan<char> values);

  void WriteStringWithExactCharCount(string value, int charCount);
  void WriteStringWithExactCharCount(ReadOnlySpan<char> values, int charCount);

  void WriteStringWithExactCharCount(TextEncoding encodingType,
                                     string value,
                                     int charCount);
  void WriteStringWithExactCharCount(TextEncoding encodingType,
                                     ReadOnlySpan<char> values,
                                     int charCount);
  void WriteStringWithExactCharCount(Encoding encoding,
                                     string value,
                                     int charCount);
  void WriteStringWithExactCharCount(Encoding encoding,
                                     ReadOnlySpan<char> values,
                                     int charCount);

  void WriteStringWithExactCharCount(string value, int charCount, char padChar);
  void WriteStringWithExactCharCount(ReadOnlySpan<char> values,
                                     int charCount,
                                     char padChar);
  void WriteStringWithExactCharCount(TextEncoding encodingType,
                                     string value,
                                     int charCount,
                                     char padChar);
  void WriteStringWithExactCharCount(TextEncoding encodingType,
                                     ReadOnlySpan<char> values,
                                     int charCount,
                                     char padChar);
  void WriteStringWithExactCharCount(Encoding encoding,
                                     string value,
                                     int charCount,
                                     char padChar);
  void WriteStringWithExactCharCount(Encoding encoding,
                                     ReadOnlySpan<char> values,
                                     int charCount,
                                     char padChar);

  void WriteStringWithExactByteCount(
      string value,
      int byteCount,
      char padChar = '\0');
  void WriteStringWithExactByteCount(
      ReadOnlySpan<char> values,
      int byteCount,
      char padChar = '\0');
  void WriteStringWithExactByteCount(
      TextEncoding encodingType,
      string value,
      int byteCount,
      char padChar = '\0');
  void WriteStringWithExactByteCount(
      TextEncoding encodingType,
      ReadOnlySpan<char> values,
      int byteCount,
      char padChar = '\0');
  void WriteStringWithExactByteCount(
      Encoding encoding,
      string value,
      int byteCount,
      char padChar = '\0');
  void WriteStringWithExactByteCount(
      Encoding encoding,
      ReadOnlySpan<char> values,
      int byteCount,
      char padChar = '\0');

  void WriteLine();
  void WriteLine(string value);
  void WriteLine(ReadOnlySpan<char> values);
  void WriteLine(TextEncoding encodingType, string value);
  void WriteLine(TextEncoding encodingType, ReadOnlySpan<char> values);
  void WriteLine(Encoding encoding, string value);
  void WriteLine(Encoding encoding, ReadOnlySpan<char> values);

  void WriteFixedPoint(
      float value,
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType);
  void WriteFixedPoint(
      double value,
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType);

  void WriteBom(Endianness value, ushort bigEndianBom = 0xFEFF);
  void WriteBomUInt16(ushort value, ushort bigEndianBom = 0xFEFF);

  void Close();


  // Synchronous Positions, Labels & Patches

  long ScopedWrite(Action scopedWrite);
  void ScopedWrite(BinaryTransformHandler transform, Action scopedWrite);
  void ScopedWrite(Stream transformedStream, Action scopedWrite);

  void BeginTransformWrite();
  void EndTransformWrite(BinaryTransformHandler transform);
  void AbortTransformWrite();

  long GetLocalPosition();
  long GetLocalPosition(long absolutePosition);
  long GetAbsolutePosition();

  WriterPatch ReservePatch(IntegerType integerType);
  void ResolvePatch(WriterPatch patch, long value);

  WriterLabel CreateLabel();
  void MarkLabel(WriterLabel label);
  void WritePointerToLabel(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToSelf(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToMember(
      IntegerType integerType,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToQueue(
      IntegerType integerType,
      WriterLabel label,
      string queueName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToQueue<TKey>(
      IntegerType integerType,
      WriterLabel label,
      TKey queueKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum;
  void WritePointerToLabelRelativeToQueue(
      IntegerType integerType,
      WriterLabel label,
      SchemaKey queueKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);

  void WriteComputedFixup(
      IntegerType integerType,
      WriterLabel startLabel,
      WriterLabel endLabel,
      ComputedFixupHandler computeValue);

  void WriteComputedFixupRelativeToScope(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      ComputedFixupHandler computeValue,
      string? endMemberPath = null,
      int endParentScopeHops = 0);


  // Container & Member Scopes

  bool IsCurrentScopeTracked { get; }
  void PushContainerScope();
  void PushTrackedContainerScope(bool cascadeToChildren = false);
  void PopContainerScope();

  void MarkStartOfMember(string memberName);
  void MarkStartOfTrackedMember(string memberName);
  void MarkStartOfElement(int index);
  void MarkEndOfMember();
  void MarkEndOfTrackedMember();
  void PushMemberScope();
  void PopMemberScope();


  // Member & Stream Size / Pointer Fixups

  void WriteSizeOfStream(
      IntegerType integerType,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0);
  void WriteSizeOfBasePositionScope(
      IntegerType integerType,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0);
  void WriteSizeOfMemberRelativeToScope(
      IntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0);

  void WritePointerToMemberRelativeToScope(
      IntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1);
  void WritePointerToMemberRelativeToSelf(
      IntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1);
  void WritePointerToMemberRelativeToMember(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1);
  void WritePointerToMemberRelativeToQueue(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string queueName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1);
  void WritePointerToMemberRelativeToQueue<TKey>(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      TKey queueKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
      where TKey : unmanaged, Enum;
  void WritePointerToMemberRelativeToQueue(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      SchemaKey queueKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1);


  // Shared Writes

  bool TryBeginSharedWrite(object instance, out SharedWriteHandle handle);
  void BeginSharedWrite(SharedWriteHandle handle);
  void EndSharedWrite(SharedWriteHandle handle);
  void MarkSharedMember(string memberName, SharedWriteHandle handle);
  void AliasLabelToSharedStart(WriterLabel label, SharedWriteHandle handle);


  // Queues

  void PushQueueScope(string queueName);
  void PushQueueScope<TKey>(TKey queueKey) where TKey : unmanaged, Enum;
  void PushQueueScope(SchemaKey queueKey);
  void DeferToQueue(string queueName, Action<IBinaryWriter> write);
  void DeferToQueue<TKey>(TKey queueKey, Action<IBinaryWriter> write)
      where TKey : unmanaged, Enum;
  void DeferToQueue(SchemaKey queueKey, Action<IBinaryWriter> write);
  void DeferToQueue<TState>(string queueName, TState state, Action<IBinaryWriter, TState> write);
  void DeferToQueue<TKey, TState>(TKey queueKey, TState state, Action<IBinaryWriter, TState> write)
      where TKey : unmanaged, Enum;
  void DeferToQueue<TState>(SchemaKey queueKey, TState state, Action<IBinaryWriter, TState> write);
  void DeferToQueue(string queueName, Action write);
  void DeferToQueue<TKey>(TKey queueKey, Action write)
      where TKey : unmanaged, Enum;
  void DeferToQueue(SchemaKey queueKey, Action write);
  void PopAndEmitQueueScope(string queueName);
  void PopAndEmitQueueScope<TKey>(TKey queueKey) where TKey : unmanaged, Enum;
  void PopAndEmitQueueScope(SchemaKey queueKey);
}

