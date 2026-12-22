using System.Security;
using System.Text;

using schema.binary.steps;


namespace schema.binary.codegen;

internal static class SchemaRemarksFormatting {
  public static string Escape(string value)
    => (SecurityElement.Escape(value) ?? "")
       .Replace("\r", "\\r")
       .Replace("\n", "\\n");

  public static string FormatBytesWord(int count)
    => count == 1 ? "1 byte" : $"{count} bytes";

  public static string FormatByteCount(int count) => $"{count} B";

  public static string FormatOffset(int? offset)
    => offset == null ? "(indeterminate)" : $"0x{offset.Value:X2}";

  public static string FormatIntegerType(IntegerType type)
    => type switch {
        IntegerType.SByte   => "I8",
        IntegerType.Byte    => "U8",
        IntegerType.Int16   => "I16",
        IntegerType.UInt16  => "U16",
        IntegerType.Int24   => "I24",
        IntegerType.UInt24  => "U24",
        IntegerType.Int32   => "I32",
        IntegerType.UInt32  => "U32",
        IntegerType.Int64   => "I64",
        IntegerType.UInt64  => "U64",
        IntegerType.ULeb128 => "ULeb128",
        IntegerType.SLeb128 => "SLeb128",
        IntegerType.Vlq     => "Vlq",
        IntegerType.ZigZag32 => "ZigZag32",
        IntegerType.ZigZag64 => "ZigZag64",
        _                   => type.ToString(),
    };

  public static string FormatNumberType(NumberType type)
    => type switch {
        NumberType.Half    => "F16",
        NumberType.Single  => "F32",
        NumberType.Double  => "F64",
        NumberType.SNorm8  => "SNorm8",
        NumberType.UNorm8  => "UNorm8",
        NumberType.SNorm16 => "SNorm16",
        NumberType.UNorm16 => "UNorm16",
        _                  => FormatIntegerType(type.AsIntegerType()),
    };

  public static string FormatPrimitiveType(SchemaPrimitiveType type)
    => type switch {
        SchemaPrimitiveType.Boolean => "bool",
        SchemaPrimitiveType.Char    => "char",
        SchemaPrimitiveType.SByte   => "I8",
        SchemaPrimitiveType.Byte    => "U8",
        SchemaPrimitiveType.Int16   => "I16",
        SchemaPrimitiveType.UInt16  => "U16",
        SchemaPrimitiveType.Int24   => "I24",
        SchemaPrimitiveType.UInt24  => "U24",
        SchemaPrimitiveType.Int32   => "I32",
        SchemaPrimitiveType.UInt32  => "U32",
        SchemaPrimitiveType.Int64   => "I64",
        SchemaPrimitiveType.UInt64  => "U64",
        SchemaPrimitiveType.Int128  => "I128",
        SchemaPrimitiveType.UInt128 => "U128",
        SchemaPrimitiveType.ULeb128 => "ULeb128",
        SchemaPrimitiveType.SLeb128 => "SLeb128",
        SchemaPrimitiveType.Vlq     => "Vlq",
        SchemaPrimitiveType.ZigZag32 => "ZigZag32",
        SchemaPrimitiveType.ZigZag64 => "ZigZag64",
        SchemaPrimitiveType.Half    => "F16",
        SchemaPrimitiveType.Single  => "F32",
        SchemaPrimitiveType.Double  => "F64",
        SchemaPrimitiveType.Decimal => "Decimal",
        SchemaPrimitiveType.SNorm8  => "SNorm8",
        SchemaPrimitiveType.UNorm8  => "UNorm8",
        SchemaPrimitiveType.SNorm16 => "SNorm16",
        SchemaPrimitiveType.UNorm16 => "UNorm16",
        _                           => type.ToString(),
    };

  public static string FormatEncoding(TextEncoding encoding)
    => encoding switch {
        TextEncoding.Ascii       => "ASCII",
        TextEncoding.Latin1      => "Latin1",
        TextEncoding.Windows1252 => "Windows1252",
        TextEncoding.Utf8        => "UTF8",
        TextEncoding.Utf16       => "UTF16",
        TextEncoding.Utf32       => "UTF32",
        TextEncoding.ShiftJis    => "ShiftJIS",
        _                        => encoding.ToString(),
    };

  public static string FormatShortTypeName(string qualifiedName) {
    if (string.IsNullOrEmpty(qualifiedName)) {
      return "";
    }

    var trimmed = qualifiedName.Trim().TrimEnd('?');
    if (trimmed.StartsWith("global::")) {
      trimmed = trimmed.Substring("global::".Length);
    }

    // Find the last top-level '.' outside '<...>' generic argument lists.
    var depth = 0;
    var lastTopDot = -1;
    for (var i = 0; i < trimmed.Length; ++i) {
      var ch = trimmed[i];
      if (ch == '<') {
        ++depth;
      } else if (ch == '>' && depth > 0) {
        --depth;
      } else if (ch == '.' && depth == 0) {
        lastTopDot = i;
      }
    }

    if (lastTopDot >= 0 && lastTopDot + 1 < trimmed.Length) {
      trimmed = trimmed.Substring(lastTopDot + 1);
    }

    var angleIdx = trimmed.IndexOf('<');
    if (angleIdx == -1) {
      return trimmed;
    }

    var closeAngleIdx = -1;
    depth = 0;
    for (var i = angleIdx; i < trimmed.Length; ++i) {
      if (trimmed[i] == '<') {
        ++depth;
      } else if (trimmed[i] == '>') {
        --depth;
        if (depth == 0) {
          closeAngleIdx = i;
          break;
        }
      }
    }

    if (closeAngleIdx <= angleIdx) {
      return trimmed;
    }

    var shortOuter = trimmed.Substring(0, angleIdx);
    var inner = trimmed.Substring(angleIdx + 1, closeAngleIdx - angleIdx - 1);
    var tail = closeAngleIdx + 1 < trimmed.Length
        ? trimmed.Substring(closeAngleIdx + 1)
        : "";

    var sb = new StringBuilder();
    sb.Append(shortOuter);
    sb.Append('<');
    depth = 0;
    var segStart = 0;
    for (var i = 0; i <= inner.Length; ++i) {
      if (i == inner.Length || (inner[i] == ',' && depth == 0)) {
        if (segStart > 0) {
          sb.Append(", ");
        }
        sb.Append(FormatShortTypeName(inner.Substring(segStart, i - segStart).Trim()));
        segStart = i + 1;
      } else if (inner[i] == '<') {
        ++depth;
      } else if (inner[i] == '>' && depth > 0) {
        --depth;
      }
    }
    sb.Append('>');
    sb.Append(tail);
    return sb.ToString();
  }
}

