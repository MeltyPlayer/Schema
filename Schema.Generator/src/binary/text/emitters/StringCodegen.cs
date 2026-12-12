using System;

using schema.binary.attributes;
using schema.util.asserts;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text.emitters;

internal static class StringCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      ISchemaValueMember member,
      bool inBlock) {
    var stringType =
        Asserts.CastNonnull(member.MemberType as IStringType);
    var memberName = member.Name.EscapeKeyword();

    var (encodingArg, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(stringType.EncodingType);

    if (stringType.IsReadOnly) {
      EmitAssertStringValue(sw, stringType, $"this.{memberName}");
      return;
    }

    void WriteAssignString(string valueExpr) {
      if (member.IsShared) {
        sw.WriteLine($"{READER_}.SetShared(_absPos, {valueExpr});");
      }
      sw.WriteLine($"this.{memberName} = {valueExpr};");
    }

    if (member.IsShared) {
      if (!inBlock) {
        sw.EnterBlock();
      }
      sw.WriteLine($"var _absPos = {READER_}.GetAbsolutePosition();");
      sw.EnterBlock($"if ({READER_}.TryGetShared<string>(_absPos, out var _shared))");
      sw.WriteLine($"this.{memberName} = _shared;");
      sw.ExitBlock();
      sw.EnterBlock("else");
    }

    if (stringType.LengthSourceType == StringLengthType.NullTerminated) {
      WriteAssignString($"{READER_}.ReadNullTerminatedString({encodingArg})");
    } else if (stringType.LengthSourceType == StringLengthType.TerminatedBy) {
      var charLiteral =
          CodegenFormatting.FormatCharLiteral(stringType.Terminator);
      WriteAssignString($"{READER_}.ReadUpTo({encodingWithComma}{charLiteral})");
    } else if (stringType.LengthSourceType == StringLengthType.Const) {
      var constLength = stringType.ConstLength;
      var readValue = constLength == 0
          ? "\"\""
          : $"{READER_}.ReadString({encodingWithComma}{constLength})";
      WriteAssignString(readValue);
    } else if (stringType.LengthSourceType == StringLengthType.ImmediateValue) {
      var readType =
          SchemaGeneratorUtil.GetIntLabel(stringType.ImmediateLengthType);
      if (!inBlock && !member.IsShared) {
        sw.EnterBlock();
      }

      var lenCast = stringType.ImmediateLengthType is SchemaIntegerType.UInt64
                                                   or SchemaIntegerType.ULeb128
                                                   or SchemaIntegerType.Vlq
          ? "(long) "
          : "";
      sw.WriteLine($"var l = {READER_}.Read{readType}();");
      WriteAssignString($"{READER_}.ReadString({encodingWithComma}{lenCast}l)");

      if (!inBlock && !member.IsShared) {
        sw.ExitBlock();
      }
    } else if (stringType.LengthSourceType == StringLengthType.OtherMember) {
      var lengthMember = stringType.LengthMember!;
      var lengthPath = CodegenFormatting.FormatEscapedMemberPath(lengthMember.Name);
      var castText = lengthMember.PrimitiveType == SchemaPrimitiveType.UInt64
          ? "(long) "
          : "";
      WriteAssignString(
          $"{READER_}.ReadString({encodingWithComma}{castText}this.{lengthPath})");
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
    if (stringType.LengthSourceType == StringLengthType.NullTerminated) {
      sw.WriteLine(
          $"{READER_}.AssertNullTerminatedString({encodingWithComma}{expectedExpr});");
    } else if (stringType.LengthSourceType == StringLengthType.TerminatedBy) {
      var charLiteral =
          CodegenFormatting.FormatCharLiteral(stringType.Terminator);
      sw.WriteLine(
          $"{READER_}.AssertString(StringEncodingType.{stringType.EncodingType}, {expectedExpr});");
      sw.WriteLine(
          $"{READER_}.AssertChar(StringEncodingType.{stringType.EncodingType}, {charLiteral});");
    } else {
      sw.WriteLine(
          $"{READER_}.AssertString({encodingWithComma}{expectedExpr});");
    }
  }

  public static string EmitReadElementExpr(
      ISourceWriter sw,
      IStringType stringElementType,
      bool includeOtherMemberLength) {
    var (encodingArg, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(stringElementType.EncodingType);

    if (stringElementType.LengthSourceType == StringLengthType.NullTerminated) {
      return $"{READER_}.ReadNullTerminatedString({encodingArg})";
    }

    if (stringElementType.LengthSourceType == StringLengthType.TerminatedBy) {
      var charLiteral =
          CodegenFormatting.FormatCharLiteral(stringElementType.Terminator);
      return $"{READER_}.ReadUpTo({encodingWithComma}{charLiteral})";
    }

    if (stringElementType.LengthSourceType == StringLengthType.Const) {
      return stringElementType.ConstLength == 0
          ? "\"\""
          : $"{READER_}.ReadString({encodingWithComma}{stringElementType.ConstLength})";
    }

    if (stringElementType.LengthSourceType == StringLengthType.ImmediateValue) {
      var lenReadMethod = SchemaGeneratorUtil.GetIntLabel(
          stringElementType.ImmediateLengthType);
      var lenCast = stringElementType.ImmediateLengthType is SchemaIntegerType.UInt64
                                                          or SchemaIntegerType.ULeb128
                                                          or SchemaIntegerType.Vlq
          ? "(long) "
          : "";
      sw.WriteLine($"var l = {READER_}.Read{lenReadMethod}();");
      return $"{READER_}.ReadString({encodingWithComma}{lenCast}l)";
    }

    if (includeOtherMemberLength &&
        stringElementType.LengthSourceType == StringLengthType.OtherMember) {
      var lenMember = stringElementType.LengthMember!;
      var lenPath = CodegenFormatting.FormatEscapedMemberPath(lenMember.Name);
      var castText = lenMember.PrimitiveType == SchemaPrimitiveType.UInt64
          ? "(long) "
          : "";
      return $"{READER_}.ReadString({encodingWithComma}{castText}this.{lenPath})";
    }

    return $"{READER_}.ReadNullTerminatedString({encodingArg})";
  }

  public static void EmitWriteMember(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName) {
    PrimitiveCodegen.EmitTrackedMember(
        sw,
        member,
        writerName,
        () => EmitWriteStringValue(
            sw,
            Asserts.CastNonnull(member.MemberType as IStringType),
            $"this.{member.Name.EscapeKeyword()}",
            writerName,
            defaultUnspecifiedAsRaw: true));
  }

  public static void EmitWriteStringValue(
      ISourceWriter sw,
      IStringType stringType,
      string valueExpr,
      string writerName,
      bool defaultUnspecifiedAsRaw = false) {
    var (_, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(stringType.EncodingType);

    if (stringType.LengthSourceType == StringLengthType.NullTerminated ||
        (!defaultUnspecifiedAsRaw &&
         stringType.LengthSourceType == StringLengthType.Unspecified)) {
      sw.WriteLine(
          $"{writerName}.WriteNullTerminatedString({encodingWithComma}{valueExpr});");
    } else if (stringType.LengthSourceType == StringLengthType.TerminatedBy) {
      var charLiteral =
          CodegenFormatting.FormatCharLiteral(stringType.Terminator);
      sw.WriteLine(
          $"{writerName}.WriteString(StringEncodingType.{stringType.EncodingType}, {valueExpr});");
      sw.WriteLine(
          $"{writerName}.WriteChar(StringEncodingType.{stringType.EncodingType}, {charLiteral});");
    } else if (stringType.LengthSourceType == StringLengthType.Const) {
      sw.WriteLine(
          $"{writerName}.WriteStringWithExactLength({encodingWithComma}{valueExpr}, {stringType.ConstLength});");
    } else if (stringType.LengthSourceType == StringLengthType.ImmediateValue) {
      var immediateLengthType = stringType.ImmediateLengthType;
      var castText = !immediateLengthType.CanAcceptAnInt32()
          ? $"({immediateLengthType.GetTypeName()}) "
          : "";
      var accessText = $"{valueExpr}.Length";
      var writeType = immediateLengthType.GetIntLabel();
      sw.WriteLine($"{writerName}.Write{writeType}({castText}{accessText});")
        .WriteLine($"{writerName}.WriteString({encodingWithComma}{valueExpr});");
    } else {
      sw.WriteLine($"{writerName}.WriteString({encodingWithComma}{valueExpr});");
    }
  }
}
