using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.diagnostics;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class InjectValidator : IContainerValidator {
  public static readonly Rule
      INJECT_MEMBER_MUST_BE_MUTABLE_RULE = new(
          $"[{nameof(InjectFromContextAttribute)}] member must be mutable",
          $"Member '{{0}}' with [{nameof(InjectFromContextAttribute)}] cannot be readonly, getter-only, or init-only.");

  public static readonly Rule
      INJECT_CONFLICTS_WITH_OTHER_ATTRIBUTES_RULE = new(
          $"[{nameof(InjectFromContextAttribute)}] cannot be combined with serialization or [{nameof(ProvideToContextAttribute)}] attributes",
          $"Member '{{0}}' with [{nameof(InjectFromContextAttribute)}] cannot be combined with [{nameof(IgnoreAttribute)}], [{nameof(ProvideToContextAttribute)}], [{nameof(RPositionAttribute)}], or section/union attributes.");

  public static readonly Rule
      INJECT_CANNOT_TARGET_MARKER_TYPE_RULE = new(
          $"[{nameof(InjectFromContextAttribute)}] cannot target marker type",
          $"Member '{{0}}' cannot inject marker type '{{1}}' via [{nameof(InjectFromContextAttribute)}].");

  public static readonly Rule
      INJECT_INVALID_KEY_RULE = new(
          $"Invalid [{nameof(InjectFromContextAttribute)}] key",
          $"Member '{{0}}' specifies an invalid [{nameof(InjectFromContextAttribute)}] key. Keys must be non-empty strings or enum values.");

  public static readonly Rule
      INJECT_DUPLICATE_KEY_RULE = new(
          $"Duplicate [{nameof(InjectFromContextAttribute)}] key",
          $"Member '{{0}}' cannot specify both a positional key and the named Key property on [{nameof(InjectFromContextAttribute)}].");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var preReadNew = parser.ReadNewParser.AnalyzePreMemberParse(containerSymbol.TypedSymbol);
    foreach (var member in containerSymbol.TypedSymbol.GetInstanceMembers()) {
      if (member is not (IFieldSymbol or IPropertySymbol)) {
        continue;
      }

      var memberBetter = containerSymbol.GetMember(member);
      if (!member.HasAttribute<InjectFromContextAttribute>()) {
        continue;
      }

      foreach (var attrData in member.GetAttributeData<InjectFromContextAttribute>()) {
        SchemaKeyParser.TryParseInjectAttribute(attrData, out _, out var keyError);
        if (keyError == KeyParseError.DUPLICATE_KEY) {
          memberBetter.Report(INJECT_DUPLICATE_KEY_RULE);
        } else if (keyError == KeyParseError.INVALID_KEY) {
          memberBetter.Report(INJECT_INVALID_KEY_RULE);
        }
      }

      var isReadOnly = member switch {
          IFieldSymbol field => field.IsReadOnly,
          IPropertySymbol prop => prop.SetMethod is null or { IsInitOnly: true },
          _ => true,
      };
      var canAssignInReadNew =
          preReadNew.UsesReadNewConstruction &&
          (preReadNew.CtorCandidateMemberNames.Contains(member.Name) ||
           (preReadNew.TreatInitOnlyAsWritable &&
            member is IPropertySymbol { SetMethod.IsInitOnly: true }));
      if (isReadOnly && !canAssignInReadNew) {
        memberBetter.Report(INJECT_MEMBER_MUST_BE_MUTABLE_RULE);
      }

      var hasConflictingBinaryAttribute = member.GetAttributes().Any(
          a => a.AttributeClass is { } cls &&
               !cls.IsType<InjectFromContextAttribute>() &&
               cls.ToDisplayString()
                  .StartsWith("schema.binary.attributes.",
                              System.StringComparison.Ordinal));
      if (hasConflictingBinaryAttribute) {
        memberBetter.Report(INJECT_CONFLICTS_WITH_OTHER_ATTRIBUTES_RULE);
      }

      var memberType = member switch {
          IFieldSymbol f => f.Type,
          IPropertySymbol p => p.Type,
          _ => null,
      };
      if (memberType != null && ProvideValidator.IsMarkerType(memberType)) {
        memberBetter.ReportDiagnosticModel(DiagnosticModel.Create(
            INJECT_CANNOT_TARGET_MARKER_TYPE_RULE.DiagnosticDescriptor,
            member.Locations.FirstOrDefault(),
            member.Name,
            memberType.ToDisplayString()));
      }
    }

    var primaryCtorParams =
        attributes.DiConstructorParser.GetPrimaryCtorInjectedParams(containerSymbol.TypedSymbol);
    foreach (var kvp in primaryCtorParams) {
      var param = kvp.Value;
      foreach (var attrData in param.GetAttributeData<InjectFromContextAttribute>()) {
        SchemaKeyParser.TryParseInjectAttribute(attrData, out _, out var keyError);
        if (keyError == KeyParseError.DUPLICATE_KEY) {
          containerSymbol.ReportDiagnosticModel(DiagnosticModel.Create(
              INJECT_DUPLICATE_KEY_RULE.DiagnosticDescriptor,
              param.Locations.FirstOrDefault(),
              param.Name));
        } else if (keyError == KeyParseError.INVALID_KEY) {
          containerSymbol.ReportDiagnosticModel(DiagnosticModel.Create(
              INJECT_INVALID_KEY_RULE.DiagnosticDescriptor,
              param.Locations.FirstOrDefault(),
              param.Name));
        }
      }

      if (ProvideValidator.IsMarkerType(param.Type)) {
        containerSymbol.ReportDiagnosticModel(DiagnosticModel.Create(
            INJECT_CANNOT_TARGET_MARKER_TYPE_RULE.DiagnosticDescriptor,
            param.Locations.FirstOrDefault(),
            param.Name,
            param.Type.ToDisplayString()));
      }
    }
  }
}

