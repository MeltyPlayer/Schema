using System;
using System.Collections.Generic;
using System.Linq;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public byte?[] ReadBytesIncludingEmpty(ReadOnlySpan<char> separators,
                                         ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertByte_);

  public byte?[] ReadHexBytesIncludingEmpty(ReadOnlySpan<char> separators,
                                            ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexByte_,
      true);


  public sbyte?[] ReadSBytesIncludingEmpty(ReadOnlySpan<char> separators,
                                           ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertSByte_);

  public sbyte?[] ReadHexSBytesIncludingEmpty(ReadOnlySpan<char> separators,
                                              ReadOnlySpan<char>
                                                  terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexSByte_,
      true);


  public short?[] ReadInt16sIncludingEmpty(ReadOnlySpan<char> separators,
                                           ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertInt16_);

  public short?[] ReadHexInt16sIncludingEmpty(ReadOnlySpan<char> separators,
                                              ReadOnlySpan<char>
                                                  terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexInt16_,
      true);


  public ushort?[] ReadUInt16sIncludingEmpty(ReadOnlySpan<char> separators,
                                             ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertUInt16_);

  public ushort?[] ReadHexUInt16sIncludingEmpty(
      ReadOnlySpan<char> separators,
      ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexUInt16_,
      true);


  public int?[] ReadInt32sIncludingEmpty(ReadOnlySpan<char> separators,
                                         ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertInt32_);


  public int?[] ReadHexInt32sIncludingEmpty(ReadOnlySpan<char> separators,
                                            ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexInt32_,
      true);

  public uint?[] ReadUInt32sIncludingEmpty(ReadOnlySpan<char> separators,
                                           ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertUInt32_);

  public uint?[] ReadHexUInt32sIncludingEmpty(ReadOnlySpan<char> separators,
                                              ReadOnlySpan<char>
                                                  terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexUInt32_,
      true);

  public long?[] ReadInt64sIncludingEmpty(ReadOnlySpan<char> separators,
                                          ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertInt64_);

  public long?[] ReadHexInt64sIncludingEmpty(ReadOnlySpan<char> separators,
                                             ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexInt64_,
      true);


  public ulong?[] ReadUInt64sIncludingEmpty(ReadOnlySpan<char> separators,
                                            ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertUInt64_);


  public ulong?[] ReadHexUInt64sIncludingEmpty(
      ReadOnlySpan<char> separators,
      ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexUInt64_,
      true);


  public float?[] ReadSinglesIncludingEmpty(ReadOnlySpan<char> separators,
                                            ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertSingle_);

  public double?[] ReadDoublesIncludingEmpty(ReadOnlySpan<char> separators,
                                             ReadOnlySpan<char> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertDouble_);


  private IEnumerable<string> ReadSplitUpToAndPastTerminatorsIncludingEmpty_(
      ReadOnlySpan<char> separators,
      ReadOnlySpan<char> terminators) {
    var match = this.ReadUpToAndPastTerminator(terminators);
    if (match.Length == 0) {
      return [];
    }

    return match.SplitViaChar(separators, true);
  }

  private T?[] ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<T>(
      ReadOnlySpan<char> separators,
      ReadOnlySpan<char> terminators,
      ConvertSpanToValue<T> converter,
      bool isHex = false) where T : struct
    => ConvertSplitValuesIncludingEmpty_(
        this.ReadSplitUpToAndPastTerminatorsIncludingEmpty_(
            separators,
            terminators),
        converter,
        isHex);
}