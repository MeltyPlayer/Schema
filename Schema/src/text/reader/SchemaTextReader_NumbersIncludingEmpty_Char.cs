using System;
using System.Collections.Generic;
using System.Linq;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public byte?[] ReadBytesIncludingEmpty(char separators,
                                         char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertByte_);

  public byte?[] ReadHexBytesIncludingEmpty(char separators,
                                            char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexByte_,
      true);


  public sbyte?[] ReadSBytesIncludingEmpty(char separators,
                                           char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertSByte_);

  public sbyte?[] ReadHexSBytesIncludingEmpty(char separators,
                                              char
                                                  terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexSByte_,
      true);


  public short?[] ReadInt16sIncludingEmpty(char separators,
                                           char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertInt16_);

  public short?[] ReadHexInt16sIncludingEmpty(char separators,
                                              char
                                                  terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexInt16_,
      true);


  public ushort?[] ReadUInt16sIncludingEmpty(char separators,
                                             char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertUInt16_);

  public ushort?[] ReadHexUInt16sIncludingEmpty(
      char separators,
      char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexUInt16_,
      true);


  public int?[] ReadInt32sIncludingEmpty(char separators,
                                         char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertInt32_);


  public int?[] ReadHexInt32sIncludingEmpty(char separators,
                                            char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexInt32_,
      true);

  public uint?[] ReadUInt32sIncludingEmpty(char separators,
                                           char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertUInt32_);

  public uint?[] ReadHexUInt32sIncludingEmpty(char separators,
                                              char
                                                  terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexUInt32_,
      true);

  public long?[] ReadInt64sIncludingEmpty(char separators,
                                          char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertInt64_);

  public long?[] ReadHexInt64sIncludingEmpty(char separators,
                                             char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexInt64_,
      true);


  public ulong?[] ReadUInt64sIncludingEmpty(char separators,
                                            char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertUInt64_);


  public ulong?[] ReadHexUInt64sIncludingEmpty(
      char separators,
      char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertHexUInt64_,
      true);


  public float?[] ReadSinglesIncludingEmpty(char separators,
                                            char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertSingle_);

  public double?[] ReadDoublesIncludingEmpty(char separators,
                                             char terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_(separators,
      terminators,
      this.ConvertDouble_);


  private T?[] ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<T>(
      char separators,
      char terminators,
      ConvertSpanToValue<T> converter,
      bool isHex = false) where T : struct {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var section = this.ReadUpToCharSpan_(terminators, true, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      return ParseSplitSpanByCharIncludingEmpty_(section, separators, converter, isHex);
    } finally {
      sb.Dispose();
    }
  }
}