using System;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public byte[] ReadBytes(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<byte, ByteSpanParser>(
        separator, terminator);

  public byte[] ReadHexBytes(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<byte, HexByteSpanParser>(
        separator, terminator, true);

  public sbyte[] ReadSBytes(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<sbyte, SByteSpanParser>(
        separator, terminator);

  public sbyte[] ReadHexSBytes(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<sbyte, HexSByteSpanParser>(
        separator, terminator, true);

  public short[] ReadInt16s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<short, Int16SpanParser>(
        separator, terminator);

  public short[] ReadHexInt16s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<short, HexInt16SpanParser>(
        separator, terminator, true);

  public ushort[] ReadUInt16s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<ushort, UInt16SpanParser>(
        separator, terminator);

  public ushort[] ReadHexUInt16s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<ushort, HexUInt16SpanParser>(
        separator, terminator, true);

  public int[] ReadInt32s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<int, Int32SpanParser>(
        separator, terminator);

  public int[] ReadHexInt32s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<int, HexInt32SpanParser>(
        separator, terminator, true);

  public uint[] ReadUInt32s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<uint, UInt32SpanParser>(
        separator, terminator);

  public uint[] ReadHexUInt32s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<uint, HexUInt32SpanParser>(
        separator, terminator, true);

  public long[] ReadInt64s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<long, Int64SpanParser>(
        separator, terminator);

  public long[] ReadHexInt64s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<long, HexInt64SpanParser>(
        separator, terminator, true);

  public ulong[] ReadUInt64s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<ulong, UInt64SpanParser>(
        separator, terminator);

  public ulong[] ReadHexUInt64s(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<ulong, HexUInt64SpanParser>(
        separator, terminator, true);

  public float[] ReadSingles(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<float, SingleSpanParser>(
        separator, terminator);

  public double[] ReadDoubles(string separator, string terminator)
    => this.ConvertSplitUpToAndPastTerminator_<double, DoubleSpanParser>(
        separator, terminator);

  private T[] ConvertSplitUpToAndPastTerminator_<T, TParser>(
      string separator,
      string terminator,
      bool isHex = false) where TParser : struct, ISpanValueParser<T> {
    var sb = new ValueStringBuilder(stackalloc char[256]);
    try {
      var section = this.ReadUpToStringSpan_(terminator, true, ref sb, out var direct)
          ? direct
          : sb.AsSpan();
      return ParseSplitSpanByString_<T, TParser>(section, separator, isHex);
    } finally {
      sb.Dispose();
    }
  }
}