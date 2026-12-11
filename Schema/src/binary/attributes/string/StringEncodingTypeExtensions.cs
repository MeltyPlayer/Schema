using System.Text;


namespace schema.binary.attributes;

public static class StringEncodingTypeExtensions {
  private static readonly Encoding BIG_ENDIAN_UTF32_ =
      new UTF32Encoding(bigEndian: true, byteOrderMark: false);

  private static readonly Encoding SHIFT_JIS_ = CreateShiftJisEncoding_();

  private static Encoding CreateShiftJisEncoding_() {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    return Encoding.GetEncoding(932);
  }

  public static Encoding GetEncoding(
      this StringEncodingType stringEncodingType,
      Endianness endianness)
    => stringEncodingType switch {
        StringEncodingType.ASCII => Encoding.ASCII,
        StringEncodingType.UTF8  => Encoding.UTF8,
        StringEncodingType.UTF16 => endianness switch {
            Endianness.BigEndian    => Encoding.BigEndianUnicode,
            Endianness.LittleEndian => Encoding.Unicode,
        },
        StringEncodingType.UTF32 => endianness switch {
            Endianness.BigEndian    => BIG_ENDIAN_UTF32_,
            Endianness.LittleEndian => Encoding.UTF32,
        },
        StringEncodingType.SHIFT_JIS => SHIFT_JIS_,
    };

  public static int GetByteCount(
      this StringEncodingType stringEncodingType,
      string value,
      Endianness endianness)
    => stringEncodingType.GetEncoding(endianness).GetByteCount(value);
}

