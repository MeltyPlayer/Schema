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
  void MarkLabel(string labelName);
  void MarkLabel<TKey>(TKey labelKey) where TKey : unmanaged, Enum;
  void MarkLabel(SchemaKey labelKey);

  void WritePointerToLabel(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabel(
      IntegerType integerType,
      string labelName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabel<TKey>(
      IntegerType integerType,
      TKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum;
  void WritePointerToLabel(
      IntegerType integerType,
      SchemaKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelOrNull(
      IntegerType integerType,
      string labelName,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelOrNull<TKey>(
      IntegerType integerType,
      TKey labelKey,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum;
  void WritePointerToLabelOrNull(
      IntegerType integerType,
      SchemaKey labelKey,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);

  void WritePointerToLabelRelativeToSelf(
      IntegerType integerType,
      WriterLabel label,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToSelf(
      IntegerType integerType,
      string labelName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToSelf<TKey>(
      IntegerType integerType,
      TKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum;
  void WritePointerToLabelRelativeToSelf(
      IntegerType integerType,
      SchemaKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelOrNullRelativeToSelf(
      IntegerType integerType,
      SchemaKey labelKey,
      long nullValue = 0,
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
  void WritePointerToLabelRelativeToMember(
      IntegerType integerType,
      string labelName,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToMember<TKey>(
      IntegerType integerType,
      TKey labelKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum;
  void WritePointerToLabelRelativeToMember(
      IntegerType integerType,
      SchemaKey labelKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelOrNullRelativeToMember(
      IntegerType integerType,
      SchemaKey labelKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);

  void WritePointerToLabelRelativeToDeferred(
      IntegerType integerType,
      WriterLabel label,
      string deferredName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToDeferred<TKey>(
      IntegerType integerType,
      WriterLabel label,
      TKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum;
  void WritePointerToLabelRelativeToDeferred(
      IntegerType integerType,
      WriterLabel label,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToDeferred(
      IntegerType integerType,
      SchemaKey labelKey,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelOrNullRelativeToDeferred(
      IntegerType integerType,
      SchemaKey labelKey,
      SchemaKey deferredKey,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);

  void WritePointerToLabelRelativeToLabel(
      IntegerType integerType,
      WriterLabel label,
      string baseLabelName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToLabel<TKey>(
      IntegerType integerType,
      WriterLabel label,
      TKey baseLabelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum;
  void WritePointerToLabelRelativeToLabel(
      IntegerType integerType,
      WriterLabel label,
      SchemaKey baseLabelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelRelativeToLabel(
      IntegerType integerType,
      SchemaKey targetLabelKey,
      SchemaKey baseLabelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToLabelOrNullRelativeToLabel(
      IntegerType integerType,
      SchemaKey targetLabelKey,
      SchemaKey baseLabelKey,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);

  void WritePointerToDeferred(
      IntegerType integerType,
      string deferredName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferred<TKey>(
      IntegerType integerType,
      TKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum;
  void WritePointerToDeferred(
      IntegerType integerType,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredOrNull(
      IntegerType integerType,
      string deferredName,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredOrNull<TKey>(
      IntegerType integerType,
      TKey deferredKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0)
      where TKey : unmanaged, Enum;
  void WritePointerToDeferredOrNull(
      IntegerType integerType,
      SchemaKey deferredKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredRelativeToSelf(
      IntegerType integerType,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredOrNullRelativeToSelf(
      IntegerType integerType,
      SchemaKey deferredKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredRelativeToMember(
      IntegerType integerType,
      SchemaKey deferredKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredOrNullRelativeToMember(
      IntegerType integerType,
      SchemaKey deferredKey,
      string baseMemberPath,
      int baseParentScopeHops = 0,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredRelativeToDeferred(
      IntegerType integerType,
      SchemaKey targetDeferredKey,
      SchemaKey baseDeferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredOrNullRelativeToDeferred(
      IntegerType integerType,
      SchemaKey targetDeferredKey,
      SchemaKey baseDeferredKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredRelativeToLabel(
      IntegerType integerType,
      SchemaKey targetDeferredKey,
      SchemaKey baseLabelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0);
  void WritePointerToDeferredOrNullRelativeToLabel(
      IntegerType integerType,
      SchemaKey targetDeferredKey,
      SchemaKey baseLabelKey,
      bool nullWhenEmpty = false,
      long nullValue = 0,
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
  void WritePointerToMemberRelativeToDeferred(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string deferredName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1);
  void WritePointerToMemberRelativeToDeferred<TKey>(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      TKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
      where TKey : unmanaged, Enum;
  void WritePointerToMemberRelativeToDeferred(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      SchemaKey deferredKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1);
  void WritePointerToMemberRelativeToLabel(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string labelName,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1);
  void WritePointerToMemberRelativeToLabel<TKey>(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      TKey labelKey,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
      where TKey : unmanaged, Enum;
  void WritePointerToMemberRelativeToLabel(
      IntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      SchemaKey labelKey,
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


  // Deferred Blocks

  void PushDeferredScope(string deferredName);
  void PushDeferredScope<TKey>(TKey deferredKey) where TKey : unmanaged, Enum;
  void PushDeferredScope(SchemaKey deferredKey);
  void DeferTo(string deferredName, Action<IBinaryWriter> write);
  void DeferTo<TKey>(TKey deferredKey, Action<IBinaryWriter> write)
      where TKey : unmanaged, Enum;
  void DeferTo(SchemaKey deferredKey, Action<IBinaryWriter> write);
  void DeferTo<TState>(string deferredName, TState state, Action<IBinaryWriter, TState> write);
  void DeferTo<TKey, TState>(TKey deferredKey, TState state, Action<IBinaryWriter, TState> write)
      where TKey : unmanaged, Enum;
  void DeferTo<TState>(SchemaKey deferredKey, TState state, Action<IBinaryWriter, TState> write);
  void DeferTo(string deferredName, Action write);
  void DeferTo<TKey>(TKey deferredKey, Action write)
      where TKey : unmanaged, Enum;
  void DeferTo(SchemaKey deferredKey, Action write);
  void PopAndEmitDeferredScope(string deferredName, uint align = 0);
  void PopAndEmitDeferredScope<TKey>(TKey deferredKey, uint align = 0)
      where TKey : unmanaged, Enum;
  void PopAndEmitDeferredScope(SchemaKey deferredKey, uint align = 0);
}

