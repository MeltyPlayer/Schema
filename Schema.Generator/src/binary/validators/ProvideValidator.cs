using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class ProvideValidator : IContainerValidator {
  public static readonly Rule
      PROVIDE_CANNOT_BE_ON_READABLE_STRUCT_RULE = new(
          $"Container [{nameof(ProvideFromContextAttribute)}] cannot be used on readable structs",
          $"Struct '{{0}}' implements {nameof(IBinaryDeserializable)}, so [{nameof(ProvideFromContextAttribute)}] cannot be placed on the struct itself (fields would be boxed before being read). Place [{nameof(ProvideFromContextAttribute)}] on specific members or use a class.");

  public static readonly Rule
      PROVIDE_EXPORTED_TYPE_NOT_ASSIGNABLE_RULE = new(
          $"[{nameof(ProvideFromContextAttribute)}] target type does not implement exported type",
          $"'{{0}}' does not implement or inherit exported [{nameof(ProvideFromContextAttribute)}] type '{{1}}'.");

  public static readonly Rule
      PROVIDE_CANNOT_EXPORT_MARKER_TYPE_RULE = new(
          $"[{nameof(ProvideFromContextAttribute)}] cannot export marker type",
          $"'{{0}}' cannot export marker type '{{1}}' via [{nameof(ProvideFromContextAttribute)}].");

  public static readonly Rule
      PROVIDE_CANNOT_BE_COMBINED_WITH_ADD_TO_SECTION_RULE = new(
          $"[{nameof(ProvideFromContextAttribute)}] cannot be combined with [{nameof(WDeferToQueueAttribute)}]",
          $"Member '{{0}}' cannot combine [{nameof(ProvideFromContextAttribute)}] with [{nameof(WDeferToQueueAttribute)}] because deferred queue writes run out-of-line.");

  public static readonly Rule
      MISSING_PROVIDE_RULE = new(
          $"Missing [{nameof(ProvideFromContextAttribute)}] for [InjectIntoContext] descendant",
          $"Container '{{0}}' does not provide '{{1}}' required by [{nameof(InjectIntoContextAttribute)}] member '{{2}}' on '{{3}}'.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var symbol = containerSymbol.TypedSymbol;
    var containerProvides = GetProvideExportedTypes_(symbol).ToArray();
    if (containerProvides.Length > 0) {
      if (symbol.IsStruct() && symbol.IsBinaryDeserializable()) {
        containerSymbol.Report(PROVIDE_CANNOT_BE_ON_READABLE_STRUCT_RULE);
      }

      ValidateExportedTypes_(containerSymbol, symbol, symbol.Name, containerProvides);
    }

    foreach (var member in symbol.GetInstanceMembers()) {
      if (member is not (IFieldSymbol or IPropertySymbol)) {
        continue;
      }

      var memberProvides = GetProvideExportedTypes_(member).ToArray();
      if (memberProvides.Length == 0) {
        continue;
      }

      var memberBetter = containerSymbol.GetMember(member);
      var memberType = member switch {
          IFieldSymbol f => f.Type,
          IPropertySymbol p => p.Type,
          _ => null,
      };
      if (memberType != null) {
        ValidateExportedTypes_(memberBetter, memberType, member.Name, memberProvides);
      }

      if (memberBetter.HasAttribute<WDeferToQueueAttribute>()) {
        memberBetter.Report(
            PROVIDE_CANNOT_BE_COMBINED_WITH_ADD_TO_SECTION_RULE);
      }
    }
  }

  internal static IEnumerable<ITypeSymbol?> GetProvideExportedTypes_(
      ISymbol symbol) {
    var fullName = typeof(ProvideFromContextAttribute).FullName;
    foreach (var attr in symbol.GetAttributes()) {
      if (attr.AttributeClass?.ToDisplayString() == fullName ||
          attr.AttributeClass?.IsType<ProvideFromContextAttribute>() == true) {
        yield return attr.ConstructorArguments.Length > 0
            ? attr.ConstructorArguments[0].Value as ITypeSymbol
            : null;
      }
    }
  }

  internal static bool IsMarkerType(ITypeSymbol type)
    => type.SpecialType == SpecialType.System_Object ||
       type.SpecialType == SpecialType.System_ValueType ||
       type.IsType<IBinary>() ||
       type.IsType<IBinarySerializable>() ||
       type.IsType<IBinaryDeserializable>() ||
       type.IsType<IBinaryConvertible>();

  private static void ValidateExportedTypes_(
      IBetterSymbol targetReporter,
      ITypeSymbol sourceType,
      string targetDisplayName,
      IEnumerable<ITypeSymbol?> exportedTypes) {
    var nonNullableSource = sourceType.WithNullableAnnotation(
        NullableAnnotation.None);
    if (nonNullableSource is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableValueType) {
      nonNullableSource = nullableValueType.TypeArguments[0];
    }

    foreach (var exportedType in exportedTypes) {
      var location = targetReporter.Symbol.Locations.FirstOrDefault();
      if (exportedType == null) {
        if (IsMarkerType(nonNullableSource)) {
          targetReporter.ReportDiagnosticModel(DiagnosticModel.Create(
              PROVIDE_CANNOT_EXPORT_MARKER_TYPE_RULE.DiagnosticDescriptor,
              location,
              targetDisplayName,
              nonNullableSource.ToDisplayString()));
        }
        continue;
      }

      if (IsMarkerType(exportedType)) {
        targetReporter.ReportDiagnosticModel(DiagnosticModel.Create(
            PROVIDE_CANNOT_EXPORT_MARKER_TYPE_RULE.DiagnosticDescriptor,
            location,
            targetDisplayName,
            exportedType.ToDisplayString()));
        continue;
      }

      if (!nonNullableSource.Implements(exportedType)) {
        targetReporter.ReportDiagnosticModel(DiagnosticModel.Create(
            PROVIDE_EXPORTED_TYPE_NOT_ASSIGNABLE_RULE.DiagnosticDescriptor,
            location,
            targetDisplayName,
            exportedType.ToDisplayString()));
      }
    }
  }
}

