using System;
using System.Linq;

using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary.text;

internal static class CodegenFormatting {
  public static string FormatIfCondition(
      IIfAttribute ifAttribute,
      string selfAccessor = "this") {
    var target =
        $"{selfAccessor}.{FormatEscapedMemberPath(ifAttribute.OtherMember!.Name)}";
    return ifAttribute.ConditionKind switch {
        IfConditionKind.BooleanTrue  => target,
        IfConditionKind.BooleanFalse => $"!{target}",
        IfConditionKind.FlagSet =>
            $"({target} & {ifAttribute.CompareLiteral}) != 0",
        IfConditionKind.Compare => FormatCompareCondition_(
            target,
            ifAttribute),
        _ => target,
    };
  }

  private static string FormatCompareCondition_(
      string target,
      IIfAttribute ifAttribute) {
    var opText = ifAttribute.CompareOp switch {
        IfCompare.Equal          => "==",
        IfCompare.NotEqual       => "!=",
        IfCompare.Less           => "<",
        IfCompare.LessOrEqual    => "<=",
        IfCompare.Greater        => ">",
        IfCompare.GreaterOrEqual => ">=",
        _                        => "==",
    };

    var literal = ifAttribute.CompareLiteral!;
    if (ifAttribute.EnumUnderlyingTypeName is { Length: > 0 } underlying &&
        ifAttribute.CompareOp is not (IfCompare.Equal or IfCompare.NotEqual)) {
      var nullableSuffix = ifAttribute.OtherMember!.IsNullable ? "?" : "";
      return $"(({underlying}{nullableSuffix}) {target}) {opText} (({underlying}) {literal})";
    }

    return $"{target} {opText} {literal}";
  }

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

  public static bool IsUnsignedInteger(IntegerType intType)
    => intType is IntegerType.Byte
        or IntegerType.UInt16
        or IntegerType.UInt24
        or IntegerType.UInt32
        or IntegerType.UInt64;

  public static string FormatNullSentinelLiteral(
      IntegerType intType,
      long nullValue) {
    if (nullValue < 0 && IsUnsignedInteger(intType)) {
      var typeName = SchemaGeneratorUtil.GetTypeName(intType.AsNumberType());
      return $"unchecked(({typeName}) ({nullValue}L))";
    }

    return $"{nullValue}";
  }

  public static (string EncodingArg, string EncodingArgWithComma) GetEncodingArgs(
      TextEncoding encodingType) {
    var encodingArg = encodingType != TextEncoding.Ascii
        ? $"TextEncoding.{encodingType}"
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
      string selfPrefix = "") {
    var memberName = $"{selfPrefix}{FormatEscapedMemberPath(member.Name)}";
    return member.IsNullable
        ? $"{memberName}?.Length ?? 0"
        : $"{memberName}.Length";
  }

  public static string GetStringByteCountAccessor(
      IMemberReference member,
      string writerName,
      string selfPrefix = "") {
    var memberName = $"{selfPrefix}{FormatEscapedMemberPath(member.Name)}";
    if (member.StringEncoding == TextEncoding.Ascii) {
      return member.IsNullable
          ? $"{memberName}?.Length ?? 0"
          : $"{memberName}.Length";
    }

    var encodingExpr =
        $"TextEncoding.{member.StringEncoding}.GetEncoding({writerName}.Endianness)";
    return member.IsNullable
        ? $"({memberName} == null ? 0 : {encodingExpr}.GetByteCount({memberName}))"
        : $"{encodingExpr}.GetByteCount({memberName})";
  }

  public static string GetSequenceLengthAccessor(
      IMemberReference member,
      string selfPrefix = "") {
    var lengthName = member.SequenceLengthName;
    var memberName = $"{selfPrefix}{FormatEscapedMemberPath(member.Name)}";
    return member.IsNullable
        ? $"{memberName}?.{lengthName} ?? 0"
        : $"{memberName}.{lengthName}";
  }

  public static string GetSequenceByteLengthAccessor(
      IMemberReference member,
      string selfPrefix = "") {
    var elemBytes = member.FixedElementByteSize ?? 1;
    var lengthExpr = GetSequenceLengthAccessor(member, selfPrefix);
    if (elemBytes <= 1) {
      return lengthExpr;
    }

    return $"(({lengthExpr}) * {elemBytes})";
  }

  public static bool TryGetPow2Shift(uint value, out int shift) {
    if (value <= 1 || (value & (value - 1)) != 0) {
      shift = 0;
      return false;
    }

    shift = 0;
    while ((value & 1) == 0) {
      value >>= 1;
      shift++;
    }
    return true;
  }

  public static string FormatScaledBytes(
      string rawExpr,
      uint bytesPerUnit,
      bool needsLongCast = false) {
    if (bytesPerUnit <= 1) {
      return needsLongCast ? $"(long) ({rawExpr})" : rawExpr;
    }

    if (TryGetPow2Shift(bytesPerUnit, out var shift)) {
      return $"(((long) ({rawExpr})) << {shift})";
    }

    return $"(((long) ({rawExpr})) * {bytesPerUnit}L)";
  }
}

