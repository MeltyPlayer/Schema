using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.diagnostics;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class InjectValidator : IContainerValidator {
  public static readonly Rule
      INJECT_MEMBER_MUST_BE_MUTABLE_RULE = new(
          $"[{nameof(InjectAttribute)}] member must be mutable",
          $"Member '{{0}}' with [{nameof(InjectAttribute)}] cannot be readonly, getter-only, or init-only.");

  public static readonly Rule
      INJECT_CONFLICTS_WITH_OTHER_ATTRIBUTES_RULE = new(
          $"[{nameof(InjectAttribute)}] cannot be combined with serialization or [{nameof(ProvideAttribute)}] attributes",
          $"Member '{{0}}' with [{nameof(InjectAttribute)}] cannot be combined with [{nameof(IgnoreAttribute)}], [{nameof(ProvideAttribute)}], [{nameof(RPositionAttribute)}], or section/union attributes.");

  public static readonly Rule
      INJECT_CANNOT_TARGET_MARKER_TYPE_RULE = new(
          $"[{nameof(InjectAttribute)}] cannot target marker type",
          $"Member '{{0}}' cannot inject marker type '{{1}}' via [{nameof(InjectAttribute)}].");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    foreach (var member in containerSymbol.TypedSymbol.GetInstanceMembers()) {
      if (member is not (IFieldSymbol or IPropertySymbol)) {
        continue;
      }

      var memberBetter = containerSymbol.GetMember(member);
      if (!memberBetter.HasAttribute<InjectAttribute>()) {
        continue;
      }

      var isReadOnly = member switch {
          IFieldSymbol field => field.IsReadOnly,
          IPropertySymbol prop => prop.SetMethod is null or { IsInitOnly: true },
          _ => true,
      };
      if (isReadOnly) {
        memberBetter.Report(INJECT_MEMBER_MUST_BE_MUTABLE_RULE);
      }

      if (memberBetter.HasAttribute<IgnoreAttribute>() ||
          ProvideValidator.GetProvideExportedTypes_(member).Any() ||
          memberBetter.HasAttribute<RPositionAttribute>() ||
          memberBetter.HasAttribute<WAddToSectionAttribute>() ||
          memberBetter.HasAttribute<SwitchOnAttribute>() ||
          memberBetter.HasAttribute<IfAttribute>() ||
          memberBetter.HasAttribute<RIfAttribute>()) {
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
  }
}

