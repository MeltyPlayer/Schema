using schema.util.symbols;
using schema.util.text;

namespace schema.binary.text.emitters;

internal static class ValidationCodegen {
  public static void EmitMemberValidations(
      ISourceWriter sw,
      ISchemaValueMember member,
      string memberPrefix = "this.") {
    var hasRange = member.ValidateRange is { IsValid: true };
    var hasAsserts = false;
    foreach (var assertModel in member.AssertMethods) {
      if (assertModel.IsValid) {
        hasAsserts = true;
        break;
      }
    }

    if (!hasRange && !hasAsserts) {
      return;
    }

    var valueExpr = CodegenFormatting.FormatMemberAccess(member.Name, memberPrefix);

    if (member.MemberType.IsNullable) {
      sw.EnterBlock($"if ({valueExpr} != null)");
    }

    if (hasRange) {
      var range = member.ValidateRange!;
      sw.WriteLine(
          $"Asserts.True({valueExpr} >= {range.MinLiteral} && {valueExpr} <= {range.MaxLiteral});");
    }

    var instancePrefix = memberPrefix == "_m_" ? "this." : memberPrefix;
    foreach (var assertModel in member.AssertMethods) {
      if (!assertModel.IsValid) {
        continue;
      }

      var targetPrefix = assertModel.IsStatic ? "" : instancePrefix;
      var argExpr = assertModel.TakesValue ? valueExpr : "";
      sw.WriteLine(
          $"Asserts.True({targetPrefix}{assertModel.MethodName.EscapeKeyword()}({argExpr}));");
    }

    if (member.MemberType.IsNullable) {
      sw.ExitBlock();
    }
  }

  public static void EmitContainerValidations(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      string selfAccessor = "this") {
    foreach (var assertModel in container.AssertMethods) {
      if (!assertModel.IsValid) {
        continue;
      }

      var targetPrefix = assertModel.IsStatic ? "" : $"{selfAccessor}.";
      sw.WriteLine(
          $"Asserts.True({targetPrefix}{assertModel.MethodName.EscapeKeyword()}());");
    }
  }

  public static void EmitAllValidationsForBlittable(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      string selfAccessor = "this") {
    var memberPrefix = $"{selfAccessor}.";
    foreach (var member in container.Members) {
      if (member is ISchemaValueMember { IsSkipped: false } vm) {
        EmitMemberValidations(sw, vm, memberPrefix);
      }
    }

    EmitContainerValidations(sw, container, selfAccessor);
  }
}

