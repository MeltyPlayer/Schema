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
          $"Container [{nameof(ProvideToContextAttribute)}] cannot be used on readable structs",
          $"Struct '{{0}}' implements {nameof(IBinaryDeserializable)}, so [{nameof(ProvideToContextAttribute)}] cannot be placed on the struct itself (fields would be boxed before being read). Place [{nameof(ProvideToContextAttribute)}] on specific members or use a class.");

  public static readonly Rule
      PROVIDE_EXPORTED_TYPE_NOT_ASSIGNABLE_RULE = new(
          $"[{nameof(ProvideToContextAttribute)}] target type does not implement exported type",
          $"'{{0}}' does not implement or inherit exported [{nameof(ProvideToContextAttribute)}] type '{{1}}'.");

  public static readonly Rule
      PROVIDE_CANNOT_EXPORT_MARKER_TYPE_RULE = new(
          $"[{nameof(ProvideToContextAttribute)}] cannot export marker type",
          $"'{{0}}' cannot export marker type '{{1}}' via [{nameof(ProvideToContextAttribute)}].");

  public static readonly Rule
      PROVIDE_CANNOT_BE_COMBINED_WITH_ADD_TO_SECTION_RULE = new(
          $"[{nameof(ProvideToContextAttribute)}] cannot be combined with [{nameof(WDeferToAttribute)}]",
          $"Member '{{0}}' cannot combine [{nameof(ProvideToContextAttribute)}] with [{nameof(WDeferToAttribute)}] because deferred queue writes run out-of-line.");

  public static readonly Rule
      MISSING_PROVIDE_RULE = new(
          $"Missing [{nameof(ProvideToContextAttribute)}] for [InjectFromContext] descendant",
          $"Container '{{0}}' does not provide '{{1}}' required by [{nameof(InjectFromContextAttribute)}] member '{{2}}' on '{{3}}'.");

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

      if (memberBetter.HasAttribute<WDeferToAttribute>()) {
        memberBetter.Report(
            PROVIDE_CANNOT_BE_COMBINED_WITH_ADD_TO_SECTION_RULE);
      }
    }
  }

  internal static IEnumerable<ITypeSymbol?> GetProvideExportedTypes_(
      ISymbol symbol) {
    var fullName = typeof(ProvideToContextAttribute).FullName;
    foreach (var attr in symbol.GetAttributes()) {
      if (attr.AttributeClass?.ToDisplayString() == fullName ||
          attr.AttributeClass?.IsType<ProvideToContextAttribute>() == true) {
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

