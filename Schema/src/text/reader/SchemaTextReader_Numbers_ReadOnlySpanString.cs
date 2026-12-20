using System;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public byte[] ReadBytes(ReadOnlySpan<string> separators,
                          ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<byte, ByteSpanParser>(
        separators, terminators);

  public byte[] ReadHexBytes(ReadOnlySpan<string> separators,
                             ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<byte, HexByteSpanParser>(
        separators, terminators, true);

  public sbyte[] ReadSBytes(ReadOnlySpan<string> separators,
                            ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<sbyte, SByteSpanParser>(
        separators, terminators);

  public sbyte[] ReadHexSBytes(ReadOnlySpan<string> separators,
                               ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<sbyte, HexSByteSpanParser>(
        separators, terminators, true);

  public short[] ReadInt16s(ReadOnlySpan<string> separators,
                            ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<short, Int16SpanParser>(
        separators, terminators);

  public short[] ReadHexInt16s(ReadOnlySpan<string> separators,
                               ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<short, HexInt16SpanParser>(
        separators, terminators, true);

  public ushort[] ReadUInt16s(ReadOnlySpan<string> separators,
                              ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<ushort, UInt16SpanParser>(
        separators, terminators);

  public ushort[] ReadHexUInt16s(ReadOnlySpan<string> separators,
                                 ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<ushort, HexUInt16SpanParser>(
        separators, terminators, true);

  public int[] ReadInt32s(ReadOnlySpan<string> separators,
                          ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<int, Int32SpanParser>(
        separators, terminators);

  public int[] ReadHexInt32s(ReadOnlySpan<string> separators,
                             ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<int, HexInt32SpanParser>(
        separators, terminators, true);

  public uint[] ReadUInt32s(ReadOnlySpan<string> separators,
                            ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<uint, UInt32SpanParser>(
        separators, terminators);

  public uint[] ReadHexUInt32s(ReadOnlySpan<string> separators,
                               ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<uint, HexUInt32SpanParser>(
        separators, terminators, true);

  public long[] ReadInt64s(ReadOnlySpan<string> separators,
                           ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<long, Int64SpanParser>(
        separators, terminators);

  public long[] ReadHexInt64s(ReadOnlySpan<string> separators,
                              ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<long, HexInt64SpanParser>(
        separators, terminators, true);

  public ulong[] ReadUInt64s(ReadOnlySpan<string> separators,
                             ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<ulong, UInt64SpanParser>(
        separators, terminators);

  public ulong[] ReadHexUInt64s(ReadOnlySpan<string> separators,
                                ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<ulong, HexUInt64SpanParser>(
        separators, terminators, true);

  public float[] ReadSingles(ReadOnlySpan<string> separators,
                             ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<float, SingleSpanParser>(
        separators, terminators);

  public double[] ReadDoubles(ReadOnlySpan<string> separators,
                              ReadOnlySpan<string> terminators)
    => this.ConvertSplitUpToAndPastTerminators_<double, DoubleSpanParser>(
        separators, terminators);

  private T[] ConvertSplitUpToAndPastTerminators_<T, TParser>(
      ReadOnlySpan<string> separators,
      ReadOnlySpan<string> terminators,
      bool isHex = false) where TParser : struct, ISpanValueParser<T> {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var section = this.ReadUpToAnyStringSpan_(terminators, true, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      return ParseSplitSpanByStrings_<T, TParser>(section, separators, isHex);
    } finally {
      sb.Dispose();
    }
  }
}