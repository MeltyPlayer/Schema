using System;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public byte?[] ReadBytesIncludingEmpty(ReadOnlySpan<string> separators,
                                         ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<byte, ByteSpanParser>(
        separators, terminators);

  public byte?[] ReadHexBytesIncludingEmpty(ReadOnlySpan<string> separators,
                                            ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<byte, HexByteSpanParser>(
        separators, terminators, true);

  public sbyte?[] ReadSBytesIncludingEmpty(ReadOnlySpan<string> separators,
                                           ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<sbyte, SByteSpanParser>(
        separators, terminators);

  public sbyte?[] ReadHexSBytesIncludingEmpty(ReadOnlySpan<string> separators,
                                              ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<sbyte, HexSByteSpanParser>(
        separators, terminators, true);

  public short?[] ReadInt16sIncludingEmpty(ReadOnlySpan<string> separators,
                                           ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<short, Int16SpanParser>(
        separators, terminators);

  public short?[] ReadHexInt16sIncludingEmpty(ReadOnlySpan<string> separators,
                                              ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<short, HexInt16SpanParser>(
        separators, terminators, true);

  public ushort?[] ReadUInt16sIncludingEmpty(ReadOnlySpan<string> separators,
                                             ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<ushort, UInt16SpanParser>(
        separators, terminators);

  public ushort?[] ReadHexUInt16sIncludingEmpty(ReadOnlySpan<string> separators,
                                                ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<ushort, HexUInt16SpanParser>(
        separators, terminators, true);

  public int?[] ReadInt32sIncludingEmpty(ReadOnlySpan<string> separators,
                                         ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<int, Int32SpanParser>(
        separators, terminators);

  public int?[] ReadHexInt32sIncludingEmpty(ReadOnlySpan<string> separators,
                                            ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<int, HexInt32SpanParser>(
        separators, terminators, true);

  public uint?[] ReadUInt32sIncludingEmpty(ReadOnlySpan<string> separators,
                                           ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<uint, UInt32SpanParser>(
        separators, terminators);

  public uint?[] ReadHexUInt32sIncludingEmpty(ReadOnlySpan<string> separators,
                                              ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<uint, HexUInt32SpanParser>(
        separators, terminators, true);

  public long?[] ReadInt64sIncludingEmpty(ReadOnlySpan<string> separators,
                                          ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<long, Int64SpanParser>(
        separators, terminators);

  public long?[] ReadHexInt64sIncludingEmpty(ReadOnlySpan<string> separators,
                                             ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<long, HexInt64SpanParser>(
        separators, terminators, true);

  public ulong?[] ReadUInt64sIncludingEmpty(ReadOnlySpan<string> separators,
                                            ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<ulong, UInt64SpanParser>(
        separators, terminators);

  public ulong?[] ReadHexUInt64sIncludingEmpty(ReadOnlySpan<string> separators,
                                                ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<ulong, HexUInt64SpanParser>(
        separators, terminators, true);

  public float?[] ReadSinglesIncludingEmpty(ReadOnlySpan<string> separators,
                                            ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<float, SingleSpanParser>(
        separators, terminators);

  public double?[] ReadDoublesIncludingEmpty(ReadOnlySpan<string> separators,
                                             ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<double, DoubleSpanParser>(
        separators, terminators);

  private T?[] ConvertSplitUpToAndPastTerminatorsIncludingEmpty_<T, TParser>(
      ReadOnlySpan<string> separators,
      ReadOnlySpan<string> terminators,
      bool isHex = false)
      where T : struct
      where TParser : struct, ISpanValueParser<T> {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var section = this.ReadUpToAnyStringSpan_(terminators, true, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      return ParseSplitSpanByStringsIncludingEmpty_<T, TParser>(section, separators, isHex);
    } finally {
      sb.Dispose();
    }
  }
}