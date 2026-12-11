using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text.emitters;

internal static class ContainerCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      IContainerMemberType containerMemberType,
      ISchemaValueMember member) {
    var memberName = member.Name.EscapeKeyword();
    var isChild = containerMemberType.IsChild;
    var isNullable = containerMemberType.IsNullable;
    var isStruct = containerMemberType.IsStruct;
    var qualifiedTypeName = containerMemberType.NonNullableQualifiedName;

    if (member.IsShared) {
      sw.EnterBlock()
        .WriteLine($"var _absPos = {READER_}.GetAbsolutePosition();")
        .EnterBlock(
            $"if ({READER_}.TryGetShared<{qualifiedTypeName}>(_absPos, out var _shared))")
        .WriteLine($"this.{memberName} = _shared;")
        .ExitBlock()
        .EnterBlock("else")
        .WriteLine($"var value = new {qualifiedTypeName}();")
        .WriteLine($"{READER_}.SetShared(_absPos, value);");
      if (isChild) {
        sw.WriteLine("value.Parent = this;");
      }
      sw.WriteLine($"value.Read({READER_});")
        .WriteLine($"this.{memberName} = value;")
        .ExitBlock()
        .ExitBlock();
      return;
    }

    if (isNullable) {
      if (isChild) {
        sw.EnterBlock()
          .WriteLine($"var value = new {qualifiedTypeName}();")
          .WriteLine("value.Parent = this;")
          .WriteLine($"value.Read({READER_});")
          .WriteLine($"this.{memberName} = value;")
          .ExitBlock();
      } else {
        sw.WriteLine(
            $"this.{memberName} = {READER_}.ReadNew<{qualifiedTypeName}>();");
      }
    } else if (isStruct) {
      sw.EnterBlock()
        .WriteLine($"var value = this.{memberName};");
      if (isChild) {
        sw.WriteLine("value.Parent = this;");
      }
      sw.WriteLine($"value.Read({READER_});")
        .WriteLine($"this.{memberName} = value;")
        .ExitBlock();
    } else {
      if (isChild) {
        sw.WriteLine($"this.{memberName}.Parent = this;");
      }
      sw.WriteLine($"this.{memberName}.Read({READER_});");
    }
  }

  public static void EmitWriteMember(
      ISourceWriter sw,
      IContainerMemberType containerMemberType,
      ISchemaValueMember member,
      string writerName) {
    var memberName = member.Name.EscapeKeyword();
    var isChild = containerMemberType.IsChild;
    var isNullable = containerMemberType.IsNullable;
    var isStruct = containerMemberType.IsStruct;

    if (isNullable && member.If == null && member.SectionName == null) {
      PrimitiveCodegen.EmitTrackedMember(
          sw,
          member,
          writerName,
          () => {
            if (!isChild) {
              sw.WriteLine($"this.{memberName}?.Write({writerName});");
              return;
            }

            sw.EnterBlock($"if (this.{memberName} != null)");
            if (isStruct) {
              sw.WriteLine($"var value = this.{memberName}.Value;")
                .WriteLine("value.Parent = this;")
                .WriteLine($"value.Write({writerName});");
            } else {
              sw.WriteLine($"this.{memberName}.Parent = this;")
                .WriteLine($"this.{memberName}.Write({writerName});");
            }
            sw.ExitBlock();
          });
      return;
    }

    var memberAccessor = isNullable && isStruct
        ? $"this.{memberName}.Value"
        : $"this.{memberName}";

    if (!isStruct) {
      if (isChild) {
        sw.WriteLine($"{memberAccessor}.Parent = this;");
      }

      PrimitiveCodegen.EmitTrackedMember(
          sw,
          member,
          writerName,
          () => sw.WriteLine($"{memberAccessor}.Write({writerName});"));
      return;
    }

    PrimitiveCodegen.EmitTrackedMember(
        sw,
        member,
        writerName,
        () => {
          if (isChild) {
            sw.EnterBlock()
              .WriteLine($"var value = {memberAccessor};")
              .WriteLine("value.Parent = this;")
              .WriteLine($"value.Write({writerName});")
              .ExitBlock();
          } else {
            sw.WriteLine($"{memberAccessor}.Write({writerName});");
          }
        });
  }
}

