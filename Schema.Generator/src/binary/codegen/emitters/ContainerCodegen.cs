using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen.emitters;

internal static class ContainerCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      IContainerMemberType containerMemberType,
      ISchemaValueMember member,
      string targetPrefix = "this.",
      string? overrideQualifiedTypeName = null) {
    var targetExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);
    var isChild = containerMemberType.IsChild;
    var isNullable = containerMemberType.IsNullable;
    var isStruct = containerMemberType.IsStruct;
    var qualifiedTypeName = overrideQualifiedTypeName ??
                            containerMemberType.NonNullableQualifiedName;
    var useStaticReadNew = !containerMemberType.ImplementsInstanceRead &&
                           containerMemberType.HasStaticReadNew;
    var hasDiCtor = containerMemberType.DiConstructor is {
                        HasDiConstructor: true,
                        IsValid: true
                    };
    var requiresDiConstruction =
        hasDiCtor || !containerMemberType.HasAccessibleParameterlessCtor;
    var parentSelf = CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix);

    if (overrideQualifiedTypeName != null &&
        targetPrefix != "this." &&
        !member.IsShared &&
        !isNullable &&
        !useStaticReadNew &&
        !requiresDiConstruction) {
      if (containerMemberType.IsReadOnly) {
        if (isChild) {
          sw.WriteLine($"{targetExpr}.Parent = {parentSelf};");
        }
        sw.WriteLine($"{targetExpr}.Read({READER_});");
      } else {
        sw.EnterBlock()
          .WriteLine($"var value = {targetExpr};");
        if (isChild) {
          sw.WriteLine($"value.Parent = {parentSelf};");
        }
        sw.WriteLine($"value.Read({READER_});")
          .WriteLine($"{targetExpr} = value;")
          .ExitBlock();
      }
      return;
    }

    if (member.IsShared) {
      sw.EnterBlock()
        .WriteLine($"var _absPos = {READER_}.GetAbsolutePosition();")
        .EnterBlock(
            $"if ({READER_}.TryGetShared<{qualifiedTypeName}>(_absPos, out var _shared))")
        .WriteLine($"{targetExpr} = _shared;")
        .ExitBlock()
        .EnterBlock("else");
      if (useStaticReadNew) {
        sw.WriteLine($"var value = {qualifiedTypeName}.ReadNew({READER_});")
          .WriteLine($"{READER_}.SetShared(_absPos, value);")
          .WriteLine($"{targetExpr} = value;")
          .ExitBlock()
          .ExitBlock();
      } else {
        if (hasDiCtor) {
          ProvideCodegen.WriteDiConstructorLocals(
              sw,
              containerMemberType.DiConstructor!,
              READER_,
              "_sharedDi_");
          sw.WriteLine(
              $"var value = {SharedCodegenHelpers.FormatDiConstructorCall(qualifiedTypeName, containerMemberType.DiConstructor!.Params, "_sharedDi_")};");
        } else {
          sw.WriteLine($"var value = new {qualifiedTypeName}();");
        }
        sw.WriteLine($"{READER_}.SetShared(_absPos, value);");
        if (isChild) {
          sw.WriteLine($"value.Parent = {parentSelf};");
        }
        sw.WriteLine($"value.Read({READER_});")
          .WriteLine($"{targetExpr} = value;")
          .ExitBlock()
          .ExitBlock();
      }
      return;
    }

    if (useStaticReadNew ||
        (requiresDiConstruction && !isChild && containerMemberType.HasStaticReadNew)) {
      sw.WriteLine($"{targetExpr} = {qualifiedTypeName}.ReadNew({READER_});");
      return;
    }

    if (hasDiCtor) {
      sw.EnterBlock();
      ProvideCodegen.WriteDiConstructorLocals(
          sw,
          containerMemberType.DiConstructor!,
          READER_,
          "_childDi_");
      sw.WriteLine(
          $"var value = {SharedCodegenHelpers.FormatDiConstructorCall(qualifiedTypeName, containerMemberType.DiConstructor!.Params, "_childDi_")};");
      if (isChild) {
        sw.WriteLine($"value.Parent = {parentSelf};");
      }
      sw.WriteLine($"value.Read({READER_});")
        .WriteLine($"{targetExpr} = value;")
        .ExitBlock();
      return;
    }

    if (isNullable || (targetPrefix != "this." && !isStruct)) {
      if (isChild) {
        sw.EnterBlock()
          .WriteLine($"var value = new {qualifiedTypeName}();")
          .WriteLine($"value.Parent = {parentSelf};")
          .WriteLine($"value.Read({READER_});")
          .WriteLine($"{targetExpr} = value;")
          .ExitBlock();
      } else if (containerMemberType.HasStaticReadNew && targetPrefix != "this.") {
        sw.WriteLine($"{targetExpr} = {qualifiedTypeName}.ReadNew({READER_});");
      } else {
        sw.WriteLine(
            $"{targetExpr} = {READER_}.ReadNew<{qualifiedTypeName}>();");
      }
    } else if (isStruct) {
      sw.EnterBlock()
        .WriteLine($"var value = {targetExpr};");
      if (isChild) {
        sw.WriteLine($"value.Parent = {parentSelf};");
      }
      sw.WriteLine($"value.Read({READER_});")
        .WriteLine($"{targetExpr} = value;")
        .ExitBlock();
    } else {
      if (isChild) {
        sw.WriteLine($"{targetExpr}.Parent = {parentSelf};");
      }
      sw.WriteLine($"{targetExpr}.Read({READER_});");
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

    if (isNullable && member.If == null && member.DeferredKey.IsEmpty) {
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

