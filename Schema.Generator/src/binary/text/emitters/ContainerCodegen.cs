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
      string writerName,
      string selfAccessor = "this") {
    var memberName = member.Name.EscapeKeyword();
    var isChild = containerMemberType.IsChild;
    var isNullable = containerMemberType.IsNullable;
    var isStruct = containerMemberType.IsStruct;

    if (isNullable && member.If == null && member.QueueName == null) {
      if (!isChild) {
        sw.WriteLine($"{selfAccessor}.{memberName}?.Write({writerName});");
        return;
      }

      sw.EnterBlock($"if ({selfAccessor}.{memberName} != null)");
      if (isStruct) {
        sw.WriteLine($"var value = {selfAccessor}.{memberName}.Value;")
          .WriteLine($"value.Parent = {selfAccessor};")
          .WriteLine($"value.Write({writerName});");
      } else {
        sw.WriteLine($"{selfAccessor}.{memberName}.Parent = {selfAccessor};")
          .WriteLine($"{selfAccessor}.{memberName}.Write({writerName});");
      }
      sw.ExitBlock();
      return;
    }

    var memberAccessor = isNullable && isStruct
        ? $"{selfAccessor}.{memberName}.Value"
        : $"{selfAccessor}.{memberName}";

    if (!isStruct) {
      if (isChild && member.Expectations.Count > 0) {
        sw.WriteLine($"{memberAccessor}.Parent = {selfAccessor};");
      }

      sw.WriteLine($"{memberAccessor}.Write({writerName});");
      return;
    }

    if (isChild) {
      sw.EnterBlock()
        .WriteLine($"var value = {memberAccessor};")
        .WriteLine($"value.Parent = {selfAccessor};")
        .WriteLine($"value.Write({writerName});")
        .ExitBlock();
    } else {
      sw.WriteLine($"{memberAccessor}.Write({writerName});");
    }
  }
}

