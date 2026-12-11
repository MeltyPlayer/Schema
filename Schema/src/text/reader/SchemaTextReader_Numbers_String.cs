using System;
using System.Collections.Generic;
using System.Linq;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public byte[] ReadBytes(string separator,
                          string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertByte_);

  public byte[] ReadHexBytes(string separator,
                             string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexByte_,
                                               true);


  public sbyte[] ReadSBytes(string separator,
                            string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertSByte_);

  public sbyte[] ReadHexSBytes(string separator,
                               string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexSByte_,
                                               true);


  public short[] ReadInt16s(string separator,
                            string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertInt16_);

  public short[] ReadHexInt16s(string separator,
                               string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexInt16_,
                                               true);


  public ushort[] ReadUInt16s(string separator,
                              string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertUInt16_);

  public ushort[] ReadHexUInt16s(string separator,
                                 string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexUInt16_,
                                               true);


  public int[] ReadInt32s(string separator,
                          string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertInt32_);


  public int[] ReadHexInt32s(string separator,
                             string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexInt32_,
                                               true);

  public uint[] ReadUInt32s(string separator,
                            string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertUInt32_);

  public uint[] ReadHexUInt32s(string separator,
                               string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexUInt32_,
                                               true);

  public long[] ReadInt64s(string separator,
                           string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertInt64_);

  public long[] ReadHexInt64s(string separator,
                              string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexInt64_,
                                               true);


  public ulong[] ReadUInt64s(string separator,
                             string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertUInt64_);


  public ulong[] ReadHexUInt64s(string separator,
                                string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexUInt64_,
                                               true);


  public float[] ReadSingles(string separator,
                             string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertSingle_);

  public double[] ReadDoubles(string separator,
                              string terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertDouble_);


  private IEnumerable<string> ReadSplitUpToAndPastTerminator_(
      string separator,
      string terminator) {
    var match = this.ReadUpToAndPastTerminator(terminator);
    if (match.Length == 0) {
      return [];
    }

    return match.SplitViaString(separator, false);
  }

  private T[] ConvertSplitUpToAndPastTerminator_<T>(
      string separator,
      string terminator,
      ConvertSpanToValue<T> converter,
      bool isHex = false)
    => ConvertSplitValues_(
        this.ReadSplitUpToAndPastTerminator_(separator, terminator),
        converter,
        isHex);
}