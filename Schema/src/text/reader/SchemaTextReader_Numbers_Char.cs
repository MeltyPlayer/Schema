using System;
using System.Collections.Generic;
using System.Linq;

using schema.util.strings;


namespace schema.text.reader;

public sealed partial class SchemaTextReader {
  public byte[] ReadBytes(char separator,
                          char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertByte_);

  public byte[] ReadHexBytes(char separator,
                             char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexByte_,
                                               true);


  public sbyte[] ReadSBytes(char separator,
                            char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertSByte_);

  public sbyte[] ReadHexSBytes(char separator,
                               char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexSByte_,
                                               true);


  public short[] ReadInt16s(char separator,
                            char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertInt16_);

  public short[] ReadHexInt16s(char separator,
                               char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexInt16_,
                                               true);


  public ushort[] ReadUInt16s(char separator,
                              char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertUInt16_);

  public ushort[] ReadHexUInt16s(char separator,
                                 char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexUInt16_,
                                               true);


  public int[] ReadInt32s(char separator,
                          char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertInt32_);


  public int[] ReadHexInt32s(char separator,
                             char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexInt32_,
                                               true);

  public uint[] ReadUInt32s(char separator,
                            char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertUInt32_);

  public uint[] ReadHexUInt32s(char separator,
                               char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexUInt32_,
                                               true);

  public long[] ReadInt64s(char separator,
                           char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertInt64_);

  public long[] ReadHexInt64s(char separator,
                              char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexInt64_,
                                               true);


  public ulong[] ReadUInt64s(char separator,
                             char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertUInt64_);


  public ulong[] ReadHexUInt64s(char separator,
                                char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertHexUInt64_,
                                               true);


  public float[] ReadSingles(char separator,
                             char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertSingle_);

  public double[] ReadDoubles(char separator,
                              char terminator)
    => this.ConvertSplitUpToAndPastTerminator_(separator,
                                               terminator,
                                               this.ConvertDouble_);


  private IEnumerable<string> ReadSplitUpToAndPastTerminator_(
      char separator,
      char terminator) {
    var match = this.ReadUpToAndPastTerminator(terminator);
    if (match.Length == 0) {
      return [];
    }

    return match.SplitViaChar(separator, false);
  }


  private T[] ConvertSplitUpToAndPastTerminator_<T>(
      char separator,
      char terminator,
      ConvertSpanToValue<T> converter,
      bool isHex = false)
    => ConvertSplitValues_(
        this.ReadSplitUpToAndPastTerminator_(separator, terminator),
        converter,
        isHex);
}