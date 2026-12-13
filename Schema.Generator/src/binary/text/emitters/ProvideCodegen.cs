using schema.binary.steps;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text.emitters;

internal static class ProvideCodegen {
  public static void WriteInjectAssignments(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      string readerOrWriterName) {
    foreach (var inject in container.InjectedMembers) {
      if (inject.IsReadOnly) {
        continue;
      }

      var memberName = inject.Name.EscapeKeyword();
      if (inject.IsNullable) {
        var tempVar = $"_injected_{inject.Name.TrimStart('@')}";
        var defaultExpr = inject.IsValueType
            ? $"default({inject.QualifiedTypeName}?)"
            : "default";
        sw.WriteLine(
            $"this.{memberName} = {readerOrWriterName}.TryGetProvided<{inject.QualifiedTypeName}>(out var {tempVar}) ? {tempVar} : {defaultExpr};");
      } else {
        sw.WriteLine(
            $"this.{memberName} = {readerOrWriterName}.GetProvided<{inject.QualifiedTypeName}>();");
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
      WritePushCall_(sw, "this", provide.ExportedTypeQualifiedName, readerOrWriterName);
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
    var memberAccess = $"{selfAccessor}.{step.MemberName.EscapeKeyword()}";
    if (step.RequiresNullCheck) {
      sw.EnterBlock($"if ({memberAccess} != null)");
    }

    foreach (var provide in step.Provides) {
      WritePushCall_(
          sw,
          memberAccess,
          provide.ExportedTypeQualifiedName,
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
      string readerOrWriterName) {
    if (exportedTypeQualifiedName != null) {
      sw.WriteLine(
          $"{readerOrWriterName}.PushProvided({targetExpr}, typeof({exportedTypeQualifiedName}));");
    } else {
      sw.WriteLine($"{readerOrWriterName}.PushProvided({targetExpr});");
    }

    sw.WriteLine("++_providedCount;");
  }
}

