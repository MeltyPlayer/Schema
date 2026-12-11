using System;


namespace schema;

public interface IDataWriter {
  void WriteByte(byte value);
  void WriteSByte(sbyte value);
  void WriteInt16(short value);
  void WriteUInt16(ushort value);
  void WriteInt32(int value);
  void WriteUInt32(uint value);
  void WriteInt64(long value);
  void WriteUInt64(ulong value);
  void WriteSingle(float value);
  void WriteDouble(double value);

  void WriteChar(char value);
  void WriteChars(ReadOnlySpan<char> values);

  void WriteString(string value);
}

