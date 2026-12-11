using System;

using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text.emitters;

internal static class KnownStructCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      IKnownStructMemberType knownStructMemberType,
      ISchemaValueMember member) {
    if (knownStructMemberType.IsReadOnly) {
      throw new NotSupportedException(
          $"Read-only known struct member '{member.Name}' is not supported when reading.");
    }

    sw.WriteLine(
        $"this.{member.Name.EscapeKeyword()} = {PrimitiveCodegen.GetReadOneViaMethodText(knownStructMemberType)};");
  }

  public static void EmitWriteMember(
      ISourceWriter sw,
      IKnownStructMemberType knownStructMemberType,
      ISchemaValueMember member,
      string writerName) {
    PrimitiveCodegen.EmitTrackedMember(
        sw,
        member,
        writerName,
        () => {
          var accessText = $"this.{member.Name.EscapeKeyword()}";
          if (knownStructMemberType.IsNullable) {
            accessText += ".Value";
          }

          sw.WriteLine(
              $"{GetWriteKnownStructText(knownStructMemberType, accessText, writerName)};");
        });
  }

  public static string GetWriteKnownStructText(
      IKnownStructMemberType knownStructMemberType,
      string accessText,
      string writerName) {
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
    return $"{writerName}.Write{knownStructName}({accessText})";
  }
}

