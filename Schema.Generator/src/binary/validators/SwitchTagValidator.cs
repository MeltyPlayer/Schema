using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class SwitchTagValidator : IContainerValidator {
  public static readonly Rule SWITCH_TAG_MUST_BE_MUTABLE_RULE = new(
      $"[{nameof(SwitchTagAttribute)}] member must be assignable",
      $"Member '{{0}}' with [{nameof(SwitchTagAttribute)}] cannot be readonly or getter-only without a matching constructor parameter.");

  public static readonly Rule SWITCH_TAG_CONFLICTS_WITH_OTHER_ATTRIBUTES_RULE = new(
      $"[{nameof(SwitchTagAttribute)}] cannot be combined with other schema attributes",
      $"Member '{{0}}' with [{nameof(SwitchTagAttribute)}] cannot be combined with [{nameof(IgnoreAttribute)}], [{nameof(InjectFromContextAttribute)}], [{nameof(RPositionAttribute)}], or other binary schema attributes.");

  public static readonly Rule SWITCH_TAG_MULTIPLE_ON_CONTAINER_RULE = new(
      $"Multiple [{nameof(SwitchTagAttribute)}] members on container",
      $"Type '{{0}}' defines multiple [{nameof(SwitchTagAttribute)}] members or parameters; at most one is allowed per case type.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var preReadNew = ReadNewParser.AnalyzePreMemberParse(containerSymbol.TypedSymbol);
    if (!SwitchTagParser.TryFindSwitchTag(
            containerSymbol.TypedSymbol,
            containerSymbol.TypedSymbol,
            preReadNew,
            out var resolvedNullable) ||
        resolvedNullable is not { } resolved) {
      return;
    }

    var diagTarget = resolved.DiagnosticSymbol ?? containerSymbol.Symbol;
    var loc = diagTarget.Locations.FirstOrDefault() ?? Location.None;

    if (resolved.HasMultipleSwitchTags) {
      containerSymbol.ReportDiagnosticModel(
          DiagnosticModel.Create(
              SWITCH_TAG_MULTIPLE_ON_CONTAINER_RULE.DiagnosticDescriptor,
              loc,
              containerSymbol.Name));
    }

    if (resolved.HasConflictingBinaryAttributes) {
      containerSymbol.ReportDiagnosticModel(
          DiagnosticModel.Create(
              SWITCH_TAG_CONFLICTS_WITH_OTHER_ATTRIBUTES_RULE.DiagnosticDescriptor,
              loc,
              resolved.Name));
    }

    if (resolved.HasReadOnlyError) {
      containerSymbol.ReportDiagnosticModel(
          DiagnosticModel.Create(
              SWITCH_TAG_MUST_BE_MUTABLE_RULE.DiagnosticDescriptor,
              loc,
              resolved.Name));
    }
  }
}

