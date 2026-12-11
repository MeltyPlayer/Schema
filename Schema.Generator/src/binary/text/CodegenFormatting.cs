using System;
using System.Linq;

using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary.text;

internal static class CodegenFormatting {
  public static string FormatEscapedMemberPath(string path)
    => string.Join(".", path.Split('.').Select(p => p.EscapeKeyword()));

  public static string FormatStringLiteral(string text)
    => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
        text,
        quote: true);

  public static string FormatCharLiteral(char value)
    => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
        value,
        quote: true);

  public static bool IsUnsignedInteger(SchemaIntegerType intType)
    => intType is SchemaIntegerType.Byte
        or SchemaIntegerType.UInt16
        or SchemaIntegerType.UInt24
        or SchemaIntegerType.UInt32
        or SchemaIntegerType.UInt64;

  public static string FormatNullSentinelLiteral(
      SchemaIntegerType intType,
      long nullValue) {
    if (nullValue < 0 && IsUnsignedInteger(intType)) {
      var typeName = SchemaGeneratorUtil.GetTypeName(intType.AsNumberType());
      return $"unchecked(({typeName}) ({nullValue}L))";
    }

    return $"{nullValue}";
  }

  public static (string EncodingArg, string EncodingArgWithComma) GetEncodingArgs(
      StringEncodingType encodingType) {
    var encodingArg = encodingType != StringEncodingType.Ascii
        ? $"StringEncodingType.{encodingType}"
        : "";
    var withComma = encodingArg.Length > 0 ? $"{encodingArg}, " : "";
    return (encodingArg, withComma);
  }

  public static string FormatUntilCondition(
      UntilModel until,
      string itemVarName) {
    if (until.IsPredicate) {
      var predTarget = until.IsPredicateStatic
          ? until.PredicateName!
          : $"this.{until.PredicateName}";
      var argPrefix = until.IsPredicateByIn ? "in " : "";
      return $"{predTarget}({argPrefix}{itemVarName})";
    }

    var sentinel = until.SentinelLiteral!;
    if (sentinel.EndsWith(".NaN", StringComparison.Ordinal)) {
      var nanMethod = sentinel.StartsWith("double.", StringComparison.Ordinal)
          ? "double.IsNaN"
          : "float.IsNaN";
      return $"{nanMethod}({itemVarName})";
    }

    return $"{itemVarName} == {sentinel}";
  }

  public static string GetInnerWriterName(string writerName, string rootWriterName)
    => writerName == rootWriterName ? "_bw" : $"_{writerName}";

  public static string GetStringLengthAccessor(
      IMemberReference member,
      string writerName) {
    var encodingType = member.StringEncoding;
    var memberName = FormatEscapedMemberPath(member.Name);
    if (encodingType == StringEncodingType.Ascii) {
      return member.IsNullable
          ? $"{memberName}?.Length ?? 0"
          : $"{memberName}.Length";
    }

    var byteCountExpr =
        $"StringEncodingType.{encodingType}.GetByteCount({memberName}, {writerName}.Endianness)";
    return member.IsNullable
        ? $"({memberName} != null ? {byteCountExpr} : 0)"
        : byteCountExpr;
  }

  public static string GetSequenceLengthAccessor(IMemberReference member) {
    var lengthName = member.SequenceLengthName;
    var memberName = FormatEscapedMemberPath(member.Name);
    return member.IsNullable
        ? $"{memberName}?.{lengthName} ?? 0"
        : $"{memberName}.{lengthName}";
  }
}

