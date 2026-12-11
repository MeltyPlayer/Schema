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

          var knownStructName =
              SchemaGeneratorUtil.GetKnownStructName(
                  knownStructMemberType.KnownStruct);
          sw.WriteLine($"{writerName}.Write{knownStructName}({accessText});");
        });
  }
}

