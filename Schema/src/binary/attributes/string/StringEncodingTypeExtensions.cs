using System.Text;


namespace schema.binary.attributes;

public static class StringEncodingTypeExtensions {
  private static readonly Encoding BIG_ENDIAN_UTF32_ =
      new UTF32Encoding(bigEndian: true, byteOrderMark: false);

  private static readonly Encoding LATIN1_ =
      CreateCodePageEncoding_(28591);

  private static readonly Encoding WINDOWS_1252_ =
      CreateCodePageEncoding_(1252);

  private static readonly Encoding SHIFT_JIS_ =
      CreateCodePageEncoding_(932);

  private static Encoding CreateCodePageEncoding_(int codePage) {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    return Encoding.GetEncoding(codePage);
  }

  public static Encoding GetEncoding(
      this StringEncodingType stringEncodingType,
      Endianness endianness)
    => stringEncodingType switch {
        StringEncodingType.Ascii       => Encoding.ASCII,
        StringEncodingType.Latin1      => LATIN1_,
        StringEncodingType.Windows1252 => WINDOWS_1252_,
        StringEncodingType.Utf8        => Encoding.UTF8,
        StringEncodingType.Utf16 => endianness switch {
            Endianness.BigEndian    => Encoding.BigEndianUnicode,
            Endianness.LittleEndian => Encoding.Unicode,
        },
        StringEncodingType.Utf32 => endianness switch {
            Endianness.BigEndian    => BIG_ENDIAN_UTF32_,
            Endianness.LittleEndian => Encoding.UTF32,
        },
        StringEncodingType.ShiftJis => SHIFT_JIS_,
    };

  public static int GetByteCount(
      this StringEncodingType stringEncodingType,
      string value,
      Endianness endianness)
    => stringEncodingType.GetEncoding(endianness).GetByteCount(value);
}
