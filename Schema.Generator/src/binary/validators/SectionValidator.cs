using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class SectionValidator
    : IContainerValidator, IValueMemberValidator {
  public static readonly Rule SECTION_NAME_MUST_NOT_BE_EMPTY_RULE
      = new(
          $"{nameof(WAddToSectionAttribute)} name must not be empty",
          $"Member or container '{{0}}' has a section attribute with an empty name.");

  public static readonly Rule DUPLICATE_EMIT_SECTION_RULE
      = new(
          $"Duplicate {nameof(WEmitSectionAtEndAttribute)}",
          $"Container declares duplicate {nameof(WEmitSectionAtEndAttribute)} entries for the same section.");

  public static readonly Rule EMIT_SECTION_NOT_USED_RULE
      = new(
          $"{nameof(WEmitSectionAtEndAttribute)} references an unused section",
          $"Container '{{0}}' has {nameof(WEmitSectionAtEndAttribute)}(\"{{1}}\"), which is not used by it or any reachable child within its local space.");

  public static readonly Rule MISSING_EMIT_SECTION_RULE
      = new(
          $"Missing {nameof(WEmitSectionAtEndAttribute)} for section",
          $"Container '{{0}}' can reach section '{{1}}' (from '{{2}}') without an enclosing {nameof(WEmitSectionAtEndAttribute)}.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var emitAttrs = containerSymbol.GetAttributes<WEmitSectionAtEndAttribute>()
                                   .ToArray();

    var seenEmitSections = new HashSet<string>(StringComparer.Ordinal);
    foreach (var emitAttr in emitAttrs) {
      if (string.IsNullOrWhiteSpace(emitAttr.Name)) {
        containerSymbol.Report(SECTION_NAME_MUST_NOT_BE_EMPTY_RULE);
        continue;
      }

      if (!seenEmitSections.Add(emitAttr.Name)) {
        containerSymbol.Report(DUPLICATE_EMIT_SECTION_RULE);
      }
    }
  }

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember) {
    if (!memberSymbol.TryGetAttribute<WAddToSectionAttribute>(out var sectionAttr)) {
      return;
    }

    if (string.IsNullOrWhiteSpace(sectionAttr.Name)) {
      memberSymbol.Report(SECTION_NAME_MUST_NOT_BE_EMPTY_RULE);
    }
  }
}
