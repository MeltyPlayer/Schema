using schema.binary.steps;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen.emitters;

internal static class ProvideCodegen {
  public static void WriteInjectAssignments(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      string readerOrWriterName,
      string targetPrefix = "this.") {
    var inReadNew = targetPrefix != "this.";
    foreach (var inject in container.InjectedMembers) {
      if (inReadNew ? !inject.CanAssignInReadNew : inject.IsReadOnly) {
        continue;
      }

      var targetExpr = CodegenFormatting.FormatMemberAccess(inject.Name, targetPrefix);
      if (inject.Key.IsEmpty) {
        if (inject.IsNullable) {
          var tempVar = $"_injected_{inject.Name.TrimStart('@')}";
          var defaultExpr = inject.IsValueType
              ? $"default({inject.QualifiedTypeName}?)"
              : "default";
          sw.WriteLine(
              $"{targetExpr} = {readerOrWriterName}.TryGetProvided<{inject.QualifiedTypeName}>(out var {tempVar}) ? {tempVar} : {defaultExpr};");
        } else {
          sw.WriteLine(
              $"{targetExpr} = {readerOrWriterName}.GetProvided<{inject.QualifiedTypeName}>();");
        }
      } else {
        var keyArg = CodegenFormatting.FormatSchemaKeyArgument(inject.Key);
        var typeArgs = inject.Key.IsEnum
            ? $"{inject.QualifiedTypeName}, {inject.Key.EnumQualifiedTypeName}"
            : inject.QualifiedTypeName;
        if (inject.IsNullable) {
          var tempVar = $"_injected_{inject.Name.TrimStart('@')}";
          var defaultExpr = inject.IsValueType
              ? $"default({inject.QualifiedTypeName}?)"
              : "default";
          sw.WriteLine(
              $"{targetExpr} = {readerOrWriterName}.TryGetProvided<{typeArgs}>({keyArg}, out var {tempVar}) ? {tempVar} : {defaultExpr};");
        } else {
          sw.WriteLine(
              $"{targetExpr} = {readerOrWriterName}.GetProvided<{typeArgs}>({keyArg});");
        }
      }
    }
  }

  public static void WriteProvideContainerBegin(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      string readerOrWriterName,
      bool alreadyInTry = false) {
    if (!container.HasAnyProvides) {
      return;
    }

    sw.WriteLine("var _providedCount = 0;");
    foreach (var provide in container.ContainerProvides) {
      WritePushCall_(
          sw,
          "this",
          provide.ExportedTypeQualifiedName,
          provide.Key,
          readerOrWriterName);
    }

    if (!alreadyInTry) {
      sw.EnterBlock("try");
    }
  }

  public static void WriteProvideContainerEnd(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      string readerOrWriterName,
      bool keepTryOpen = false) {
    if (!container.HasAnyProvides) {
      return;
    }

    if (!keepTryOpen) {
      sw.ExitBlock();
      sw.EnterBlock("finally");
    }
    sw.EnterBlock("for (var _i = 0; _i < _providedCount; ++_i)");
    sw.WriteLine($"{readerOrWriterName}.PopProvided();");
    sw.ExitBlock();
    if (!keepTryOpen) {
      sw.ExitBlock();
    }
  }

  public static void WriteProvideStep(
      ISourceWriter sw,
      ProvideBinaryStep step,
      string readerOrWriterName,
      string selfAccessor = "this") {
    var memberAccess = selfAccessor == "_m_"
        ? CodegenFormatting.FormatMemberAccess(step.MemberName, "_m_")
        : $"{selfAccessor}.{step.MemberName.EscapeKeyword()}";
    if (step.RequiresNullCheck) {
      sw.EnterBlock($"if ({memberAccess} != null)");
    }

    foreach (var provide in step.Provides) {
      WritePushCall_(
          sw,
          memberAccess,
          provide.ExportedTypeQualifiedName,
          provide.Key,
          readerOrWriterName);
    }

    if (step.RequiresNullCheck) {
      sw.ExitBlock();
    }
  }

  private static void WritePushCall_(
      ISourceWriter sw,
      string targetExpr,
      string? exportedTypeQualifiedName,
      SchemaKeyModel key,
      string readerOrWriterName) {
    if (!key.IsEmpty) {
      var exportedArg = exportedTypeQualifiedName != null
          ? $"typeof({exportedTypeQualifiedName})"
          : "null";
      var keyArg = CodegenFormatting.FormatSchemaKeyArgument(key);
      sw.WriteLine(
          $"{readerOrWriterName}.PushProvidedKeyed({targetExpr}, {exportedArg}, {keyArg});");
    } else if (exportedTypeQualifiedName != null) {
      sw.WriteLine(
          $"{readerOrWriterName}.PushProvided({targetExpr}, typeof({exportedTypeQualifiedName}));");
    } else {
      sw.WriteLine($"{readerOrWriterName}.PushProvided({targetExpr});");
    }

    sw.WriteLine("++_providedCount;");
  }
}

