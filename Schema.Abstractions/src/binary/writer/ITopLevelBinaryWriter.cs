using System;
using System.IO;
using System.Threading.Tasks;

using schema.binary.attributes;
using schema.util.streams;


namespace schema.binary;

public interface ITopLevelBinaryWriter : IBinaryWriter, IDisposable {
  void CompleteAndCopyTo(Stream stream);
  void CompleteAndCopyTo(ISizedWritableStream stream);

  Task CompleteAndCopyToAsync(Stream stream);
  Task CompleteAndCopyToAsync(ISizedWritableStream stream);
}

public interface IBinaryWriter
    : IDataWriter, IEndiannessStack, IPositionScopeStack, IProvidedStack {
  void Align(uint amt);
  void WriteZeros(uint count);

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

  void WriteInt64(long value);
  void WriteInt64s(ReadOnlySpan<long> values);

  void WriteUInt64(ulong value);
  void WriteUInt64s(ReadOnlySpan<ulong> values);

  void WriteHalf(float value);
  void WriteHalfs(ReadOnlySpan<float> values);

  void WriteSingles(ReadOnlySpan<float> values);

  void WriteDoubles(ReadOnlySpan<double> values);

  void WriteUn8(float value);
  void WriteUn8s(ReadOnlySpan<float> values);

  void WriteSn8(float value);
  void WriteSn8s(ReadOnlySpan<float> values);

  void WriteUn16(float value);
  void WriteUn16s(ReadOnlySpan<float> values);

  void WriteSn16(float value);
  void WriteSn16s(ReadOnlySpan<float> values);

  void WriteChar(StringEncodingType encodingType, char value);
  void WriteChars(StringEncodingType encodingType, ReadOnlySpan<char> values);

  void WriteStringNT(string value);

  void WriteString(StringEncodingType encodingType, string value);
  void WriteStringNT(StringEncodingType encodingType, string value);

  void WriteStringWithExactLength(string value, int length);

  void WriteStringWithExactLength(StringEncodingType encodingType,
                                  string value,
                                  int length);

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
  void WritePointerToLabel(SchemaIntegerType integerType, WriterLabel label);
  void WritePointerToLabelRelativeToSelf(
      SchemaIntegerType integerType,
      WriterLabel label);
  void WritePointerToLabelRelativeToMember(
      SchemaIntegerType integerType,
      WriterLabel label,
      string baseMemberPath,
      int baseParentScopeHops = 0);
  void WritePointerToLabelRelativeToQueue(
      SchemaIntegerType integerType,
      WriterLabel label,
      string queueName);


  // Container & Member Scopes

  void PushContainerScope();
  void PopContainerScope();

  void MarkStartOfMember(string memberName);
  void MarkEndOfMember();
  void PushMemberScope();
  void PopMemberScope();


  // Member & Stream Size / Pointer Fixups

  void WriteSizeOfStream(SchemaIntegerType integerType);
  void WriteSizeOfMemberRelativeToScope(
      SchemaIntegerType integerType,
      string memberPath,
      int parentScopeHops = 0);

  void WritePointerToMemberRelativeToScope(
      SchemaIntegerType integerType,
      string memberPath,
      int parentScopeHops = 0);
  void WritePointerToMemberRelativeToSelf(
      SchemaIntegerType integerType,
      string memberPath,
      int parentScopeHops = 0);
  void WritePointerToMemberRelativeToMember(
      SchemaIntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string baseMemberPath,
      int baseParentScopeHops);
  void WritePointerToMemberRelativeToQueue(
      SchemaIntegerType integerType,
      string targetMemberPath,
      int targetParentScopeHops,
      string queueName);


  // Shared Writes

  bool TryBeginSharedWrite(object instance, out SharedWriteHandle handle);
  void BeginSharedWrite(SharedWriteHandle handle);
  void EndSharedWrite(SharedWriteHandle handle);
  void MarkSharedMember(string memberName, SharedWriteHandle handle);
  void AliasLabelToSharedStart(WriterLabel label, SharedWriteHandle handle);


  // Queues

  void PushQueueScope(string queueName);
  void DeferToQueue(string queueName, Action<IBinaryWriter> write);
  void DeferToQueue(string queueName, Action write);
  void PopAndEmitQueueScope(string queueName);
}