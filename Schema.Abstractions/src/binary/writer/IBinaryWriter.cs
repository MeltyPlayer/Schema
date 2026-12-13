using System;
using System.Text;

using schema.binary.attributes;


namespace schema.binary;

public delegate long ComputedFixupHandler(ReadOnlySpan<byte> bytes);

public interface IBinaryWriter
    : IDataWriter, IEndiannessStack, IBasePositionStack, IProvidedStack {
  void Align(uint amt);
  void Align(uint amt, byte fillByte);
  void WriteZeros(uint count);
  void WriteRepeated(byte value, uint count);

  void WriteBytes(ReadOnlySpan<byte> values);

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

  void WriteChar(StringEncodingType encodingType, char value);
  void WriteChars(StringEncodingType encodingType, ReadOnlySpan<char> values);
  void WriteChar(Encoding encoding, char value);
  void WriteChars(Encoding encoding, ReadOnlySpan<char> values);

  void WriteString(ReadOnlySpan<char> values);
  void WriteString(StringEncodingType encodingType, string value);
  void WriteString(StringEncodingType encodingType, ReadOnlySpan<char> values);
  void WriteString(Encoding encoding, string value);
  void WriteString(Encoding encoding, ReadOnlySpan<char> values);

  void WriteNullTerminatedString(string value);
  void WriteNullTerminatedString(ReadOnlySpan<char> values);
  void WriteNullTerminatedString(StringEncodingType encodingType, string value);
  void WriteNullTerminatedString(StringEncodingType encodingType, ReadOnlySpan<char> values);
  void WriteNullTerminatedString(Encoding encoding, string value);
  void WriteNullTerminatedString(Encoding encoding, ReadOnlySpan<char> values);

  void WriteStringWithExactCharCount(string value, int charCount);
  void WriteStringWithExactCharCount(ReadOnlySpan<char> values, int charCount);

  void WriteStringWithExactCharCount(StringEncodingType encodingType,
                                     string value,
                                     int charCount);
  void WriteStringWithExactCharCount(StringEncodingType encodingType,
                                     ReadOnlySpan<char> values,
                                     int charCount);
  void WriteStringWithExactCharCount(Encoding encoding,
                                     string value,
                                     int charCount);
  void WriteStringWithExactCharCount(Encoding encoding,
                                     ReadOnlySpan<char> values,
                                     int charCount);

  void Close();


  // Synchronous Positions, Labels & Patches

  long ScopedWrite(Action scopedWrite);

  long GetLocalPosition();
  long GetLocalPosition(long absolutePosition);
  long GetAbsolutePosition();

  WriterPatch ReservePatch(SchemaIntegerType integerType);
  void ResolvePatch(WriterPatch patch, long value);

  WriterLabel CreateLabel();
  void MarkLabel(WriterLabel label);
  void WritePointerToLabel(
      SchemaIntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1);
  void WritePointerToLabelRelativeToSelf(
      SchemaIntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1);
  void WritePointerToLabelRelativeToMember(
      SchemaIntegerType integerType,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1);
  void WritePointerToLabelRelativeToQueue(
      SchemaIntegerType integerType,
      WriterLabel label,
      string queueName,
      uint bytesPerUnit = 1);

  void WriteComputedFixup(
      SchemaIntegerType integerType,
      WriterLabel startLabel,
      WriterLabel endLabel,
      ComputedFixupHandler computeValue);


  // Container & Member Scopes

  void PushContainerScope();
  void PushTrackedContainerScope(bool cascadeToChildren = false);
  void PopContainerScope();

  void MarkStartOfMember(string memberName);
  void MarkStartOfTrackedMember(string memberName);
  void MarkEndOfMember();
  void MarkEndOfTrackedMember();
  void PushMemberScope();
  void PopMemberScope();


  // Member & Stream Size / Pointer Fixups

  void WriteSizeOfStream(
      SchemaIntegerType integerType,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0);
  void WriteSizeOfMemberRelativeToScope(
      SchemaIntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0);

  void WritePointerToMemberRelativeToScope(
      SchemaIntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1);
  void WritePointerToMemberRelativeToSelf(
      SchemaIntegerType integerType,
      string memberPath,
      int parentScopeHops = 0,
      uint bytesPerUnit = 1);
  void WritePointerToMemberRelativeToMember(
      SchemaIntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit = 1);
  void WritePointerToMemberRelativeToQueue(
      SchemaIntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string queueName,
      uint bytesPerUnit = 1);


  // Shared Writes

  bool TryBeginSharedWrite(object instance, out SharedWriteHandle handle);
  void BeginSharedWrite(SharedWriteHandle handle);
  void EndSharedWrite(SharedWriteHandle handle);
  void MarkSharedMember(string memberName, SharedWriteHandle handle);
  void AliasLabelToSharedStart(WriterLabel label, SharedWriteHandle handle);


  // Queues

  void PushQueueScope(string queueName);
  void DeferToQueue(string queueName, Action<IBinaryWriter> write);
  void DeferToQueue<TState>(string queueName, TState state, Action<IBinaryWriter, TState> write);
  void DeferToQueue(string queueName, Action write);
  void PopAndEmitQueueScope(string queueName);
}

