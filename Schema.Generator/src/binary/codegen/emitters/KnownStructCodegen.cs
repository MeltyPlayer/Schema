using System;

using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen.emitters;

internal static class KnownStructCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      IKnownStructMemberType knownStructMemberType,
      ISchemaValueMember member,
      string targetPrefix = "this.") {
    if (knownStructMemberType.IsReadOnly) {
      throw new NotSupportedException(
          $"Read-only known struct member '{member.Name}' is not supported when reading.");
    }

    var targetExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);
    sw.WriteLine(
        $"{targetExpr} = {PrimitiveCodegen.GetReadOneViaMethodText(knownStructMemberType, targetPrefix)};");
  }

  public static void EmitWriteMember(
      ISourceWriter sw,
      IKnownStructMemberType knownStructMemberType,
      ISchemaValueMember member,
      string writerName,
      string selfAccessor = "this") {
    var accessText = $"{selfAccessor}.{member.Name.EscapeKeyword()}";
    if (knownStructMemberType.IsNullable) {
      accessText += ".Value";
    }

    sw.WriteLine(
        $"{GetWriteKnownStructText(knownStructMemberType, accessText, writerName, selfAccessor)};");
  }

  public static string GetWriteKnownStructText(
      IKnownStructMemberType knownStructMemberType,
      string accessText,
      string writerName,
      string selfAccessor = "this") {
    if (knownStructMemberType.IsColumnMajor) {
      return knownStructMemberType.KnownStruct switch {
          KnownStruct.MATRIX4X4
              => $"{writerName}.WriteMatrix4x4(System.Numerics.Matrix4x4.Transpose({accessText}))",
          KnownStruct.MATRIX3X2
              => $"{writerName}.WriteMatrix3x2Transposed({accessText})",
          _ => $"{writerName}.Write{SchemaGeneratorUtil.GetKnownStructName(knownStructMemberType.KnownStruct)}({accessText})",
      };
    }

    var knownStructName =
        SchemaGeneratorUtil.GetKnownStructName(
            knownStructMemberType.KnownStruct);
    if (knownStructMemberType.DynamicFormatNumberChain is { } dynNumChain) {
      var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);
      var fmtExpr = CodegenFormatting.FormatMemberAccess(dynNumChain.RawPath, targetPrefix);
      return $"{writerName}.Write{knownStructName}({accessText}, {fmtExpr})";
    }

    if (knownStructMemberType.NumberFormat is not (NumberType.Undefined or NumberType.Single)) {
      return $"{writerName}.Write{knownStructName}({accessText}, NumberType.{knownStructMemberType.NumberFormat})";
    }

    return $"{writerName}.Write{knownStructName}({accessText})";
  }
}

