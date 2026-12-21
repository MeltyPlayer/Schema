using System;

using schema.binary.attributes;
using schema.util.asserts;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen.emitters;

internal static class StringCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      ISchemaValueMember member,
      bool inBlock,
      string targetPrefix = "this.") {
    var stringType =
        Asserts.CastNonnull(member.MemberType as IStringType);
    var targetExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);

    var (encodingArg, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(stringType.EncodingType);

    if (stringType.IsReadOnly) {
      EmitAssertStringValue(sw, stringType, targetExpr);
      return;
    }

    void WriteAssignString(string valueExpr) {
      if (member.IsShared) {
        sw.WriteLine($"{READER_}.SetShared(_absPos, {valueExpr});");
      }
      sw.WriteLine($"{targetExpr} = {valueExpr};");
    }

    if (member.IsShared) {
      if (!inBlock) {
        sw.EnterBlock();
      }
      sw.WriteLine($"var _absPos = {READER_}.GetAbsolutePosition();");
      sw.EnterBlock($"if ({READER_}.TryGetShared<string>(_absPos, out var _shared))");
      sw.WriteLine($"{targetExpr} = _shared;");
      sw.ExitBlock();
      sw.EnterBlock("else");
    }

    if (stringType.LengthSourceType == StringCountType.NullTerminated) {
      WriteAssignString($"{READER_}.ReadNullTerminatedString({encodingArg})");
    } else if (stringType.LengthSourceType == StringCountType.TerminatedBy) {
      var charLiteral =
          CodegenFormatting.FormatCharLiteral(stringType.Terminator);
      WriteAssignString($"{READER_}.ReadUpTo({encodingWithComma}{charLiteral})");
    } else if (stringType.LengthSourceType == StringCountType.Const) {
      var constLength = stringType.ConstLength;
      var readValue = constLength == 0
          ? "\"\""
          : FormatFixedReadCall_(encodingWithComma, constLength.ToString(), stringType);
      WriteAssignString(readValue);
    } else if (stringType.LengthSourceType == StringCountType.ImmediateValue) {
      var readType =
          SchemaGeneratorUtil.GetIntLabel(stringType.ImmediateLengthType);
      if (!inBlock && !member.IsShared) {
        sw.EnterBlock();
      }

      var lenCast = stringType.ImmediateLengthType is IntegerType.UInt64
                                                   or IntegerType.ULeb128
                                                   or IntegerType.Vlq
          ? "(long) "
          : "";
      sw.WriteLine($"var l = {READER_}.Read{readType}();");
      WriteAssignString(
          FormatFixedReadCall_(encodingWithComma, $"{lenCast}l", stringType));

      if (!inBlock && !member.IsShared) {
        sw.ExitBlock();
      }
    } else if (stringType.LengthSourceType == StringCountType.OtherMember) {
      var lengthMember = stringType.LengthMember!;
      var lengthExpr = CodegenFormatting.FormatMemberAccess(lengthMember.Name, targetPrefix);
      var castText = lengthMember.PrimitiveType == SchemaPrimitiveType.UInt64
          ? "(long) "
          : "";
      WriteAssignString(
          FormatFixedReadCall_(encodingWithComma, $"{castText}{lengthExpr}", stringType));
    } else {
      throw new NotImplementedException();
    }

    if (member.IsShared) {
      sw.ExitBlock();
      if (!inBlock) {
        sw.ExitBlock();
      }
    }
  }

  public static void EmitAssertStringValue(
      ISourceWriter sw,
      IStringType stringType,
      string expectedExpr) {
    var (_, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(stringType.EncodingType);
    if (stringType.LengthSourceType == StringCountType.NullTerminated) {
      sw.WriteLine(
          $"{READER_}.AssertNullTerminatedString({encodingWithComma}{expectedExpr});");
    } else if (stringType.LengthSourceType == StringCountType.TerminatedBy) {
      var charLiteral =
          CodegenFormatting.FormatCharLiteral(stringType.Terminator);
      sw.WriteLine(
          $"{READER_}.AssertString(TextEncoding.{stringType.EncodingType}, {expectedExpr});");
      sw.WriteLine(
          $"{READER_}.AssertChar(TextEncoding.{stringType.EncodingType}, {charLiteral});");
    } else {
      sw.WriteLine(
          $"{READER_}.AssertString({encodingWithComma}{expectedExpr});");
    }
  }

  public static string EmitReadElementExpr(
      ISourceWriter sw,
      IStringType stringElementType,
      bool includeOtherMemberLength,
      string targetPrefix = "this.",
      string? elementIndexExpr = null) {
    var (encodingArg, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(stringElementType.EncodingType);

    if (stringElementType.LengthSourceType == StringCountType.NullTerminated) {
      return $"{READER_}.ReadNullTerminatedString({encodingArg})";
    }

    if (stringElementType.LengthSourceType == StringCountType.TerminatedBy) {
      var charLiteral =
          CodegenFormatting.FormatCharLiteral(stringElementType.Terminator);
      return $"{READER_}.ReadUpTo({encodingWithComma}{charLiteral})";
    }

    if (stringElementType.LengthSourceType == StringCountType.Const) {
      return stringElementType.ConstLength == 0
          ? "\"\""
          : FormatFixedReadCall_(
              encodingWithComma,
              stringElementType.ConstLength.ToString(),
              stringElementType);
    }

    if (stringElementType.LengthSourceType == StringCountType.ImmediateValue) {
      var lenReadMethod = SchemaGeneratorUtil.GetIntLabel(
          stringElementType.ImmediateLengthType);
      var lenCast = stringElementType.ImmediateLengthType is IntegerType.UInt64
                                                          or IntegerType.ULeb128
                                                          or IntegerType.Vlq
          ? "(long) "
          : "";
      sw.WriteLine($"var l = {READER_}.Read{lenReadMethod}();");
      return FormatFixedReadCall_(encodingWithComma, $"{lenCast}l", stringElementType);
    }

    if (includeOtherMemberLength &&
        stringElementType.LengthSourceType == StringCountType.OtherMember) {
      var lenMember = stringElementType.LengthMember!;
      var lenAccess = targetPrefix == "_m_"
          ? CodegenFormatting.FormatMemberAccess(lenMember.Name, "_m_")
          : $"this.{CodegenFormatting.FormatEscapedMemberPath(lenMember.Name)}";
      var castType = lenMember.IsSequence
          ? lenMember.SequenceElementPrimitiveType
          : lenMember.PrimitiveType;
      if (lenMember.IsSequence && elementIndexExpr != null) {
        lenAccess = CodegenFormatting.FormatSequenceElementAccess(
            lenAccess,
            lenMember.ReferencedSequenceType,
            elementIndexExpr);
      }
      var castText = castType == SchemaPrimitiveType.UInt64
          ? "(long) "
          : "";
      return FormatFixedReadCall_(
          encodingWithComma,
          $"{castText}{lenAccess}",
          stringElementType);
    }

    return $"{READER_}.ReadNullTerminatedString({encodingArg})";
  }

  public static void EmitWriteMember(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName,
      string selfAccessor = "this")
    => EmitWriteStringValue(
        sw,
        Asserts.CastNonnull(member.MemberType as IStringType),
        $"{selfAccessor}.{member.Name.EscapeKeyword()}",
        writerName,
        defaultUnspecifiedAsRaw: true);

  public static void EmitWriteStringValue(
      ISourceWriter sw,
      IStringType stringType,
      string valueExpr,
      string writerName,
      bool defaultUnspecifiedAsRaw = false) {
    var (_, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(stringType.EncodingType);

    if (stringType.LengthSourceType == StringCountType.NullTerminated ||
        (!defaultUnspecifiedAsRaw &&
         stringType.LengthSourceType == StringCountType.Unspecified)) {
      sw.WriteLine(
          $"{writerName}.WriteNullTerminatedString({encodingWithComma}{valueExpr});");
    } else if (stringType.LengthSourceType == StringCountType.TerminatedBy) {
      var charLiteral =
          CodegenFormatting.FormatCharLiteral(stringType.Terminator);
      sw.WriteLine(
          $"{writerName}.WriteString(TextEncoding.{stringType.EncodingType}, {valueExpr});");
      sw.WriteLine(
          $"{writerName}.WriteChar(TextEncoding.{stringType.EncodingType}, {charLiteral});");
    } else if (stringType.LengthSourceType == StringCountType.Const) {
      var writeMethod = stringType.IsByteLength
          ? "WriteStringWithExactByteCount"
          : "WriteStringWithExactCharCount";
      var padSuffix = stringType.PadChar != '\0'
          ? $", {CodegenFormatting.FormatCharLiteral(stringType.PadChar)}"
          : "";
      sw.WriteLine(
          $"{writerName}.{writeMethod}({encodingWithComma}{valueExpr}, {stringType.ConstLength}{padSuffix});");
    } else if (stringType.LengthSourceType == StringCountType.ImmediateValue) {
      var immediateLengthType = stringType.ImmediateLengthType;
      var castText = !immediateLengthType.CanAcceptAnInt32()
          ? $"({immediateLengthType.GetTypeName()}) "
          : "";
      var accessText = stringType.IsByteLength &&
                       stringType.EncodingType != TextEncoding.Ascii
          ? $"TextEncoding.{stringType.EncodingType}.GetEncoding({writerName}.Endianness).GetByteCount({valueExpr})"
          : $"{valueExpr}.Length";
      var writeType = immediateLengthType.GetIntLabel();
      sw.WriteLine($"{writerName}.Write{writeType}({castText}{accessText});")
        .WriteLine($"{writerName}.WriteString({encodingWithComma}{valueExpr});");
    } else {
      sw.WriteLine($"{writerName}.WriteString({encodingWithComma}{valueExpr});");
    }
  }

  private static string FormatFixedReadCall_(
      string encodingWithComma,
      string countExpr,
      IStringType stringType) {
    if (stringType.IsByteLength) {
      var padSuffix = !stringType.TrimPadding
          ? $", {CodegenFormatting.FormatCharLiteral(stringType.PadChar)}, false"
          : stringType.PadChar != '\0'
              ? $", {CodegenFormatting.FormatCharLiteral(stringType.PadChar)}"
              : "";
      return $"{READER_}.ReadStringWithExactByteCount({encodingWithComma}{countExpr}{padSuffix})";
    }

    if (stringType.PadChar != '\0' || !stringType.TrimPadding) {
      var trimArg = stringType.TrimPadding ? "" : ", false";
      return $"{READER_}.ReadStringWithExactCharCount({encodingWithComma}{countExpr}, {CodegenFormatting.FormatCharLiteral(stringType.PadChar)}{trimArg})";
    }

    return $"{READER_}.ReadString({encodingWithComma}{countExpr})";
  }
}
