using System;
using System.Runtime.CompilerServices;
using System.Text;


namespace schema.binary;

public static class TextEncodingExtensions {
#if NET8_0_OR_GREATER
  [ModuleInitializer]
  internal static void InitializeCodePages() {
    if (System.Threading.Interlocked.Exchange(ref codePagesRegistered_, 1) == 0) {
      Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }
  }
#endif

  private static readonly Encoding BIG_ENDIAN_UTF32_ =
      new UTF32Encoding(bigEndian: true, byteOrderMark: false);

  private static int codePagesRegistered_ = 0;

#if NET5_0_OR_GREATER
  private static readonly Encoding LATIN1_ = Encoding.Latin1;
#else
  private static readonly Lazy<Encoding> LATIN1_ =
      new(() => CreateCodePageEncoding_(28591));
#endif

  private static readonly Lazy<Encoding> WINDOWS_1252_ =
      new(() => CreateCodePageEncoding_(1252));

  private static readonly Lazy<Encoding> SHIFT_JIS_ =
      new(() => CreateCodePageEncoding_(932));

  private static Encoding CreateCodePageEncoding_(int codePage) {
    if (System.Threading.Interlocked.Exchange(ref codePagesRegistered_, 1) == 0) {
      Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }
    return Encoding.GetEncoding(codePage);
  }

  public static Encoding GetEncoding(
      this TextEncoding encodingType,
      Endianness endianness)
    => encodingType switch {
        TextEncoding.Ascii       => Encoding.ASCII,
#if NET5_0_OR_GREATER
        TextEncoding.Latin1      => LATIN1_,
#else
        TextEncoding.Latin1      => LATIN1_.Value,
#endif
        TextEncoding.Windows1252 => WINDOWS_1252_.Value,
        TextEncoding.Utf8        => Encoding.UTF8,
        TextEncoding.Utf16 => endianness switch {
            Endianness.BigEndian    => Encoding.BigEndianUnicode,
            Endianness.LittleEndian => Encoding.Unicode,
        },
        TextEncoding.Utf32 => endianness switch {
            Endianness.BigEndian    => BIG_ENDIAN_UTF32_,
            Endianness.LittleEndian => Encoding.UTF32,
        },
        TextEncoding.ShiftJis => SHIFT_JIS_.Value,
    };

  public static int GetByteCount(
      this TextEncoding encodingType,
      string value,
      Endianness endianness)
    => encodingType.GetEncoding(endianness).GetByteCount(value);
}

