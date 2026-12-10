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

  public static readonly Rule SECTION_ALIGN_MUST_BE_POSITIVE_RULE
      = new(
          "Section alignment must be at least 1",
          $"Member or container '{{0}}' specifies section alignment 0, which is invalid.");

  public static readonly Rule DUPLICATE_EMIT_SECTION_RULE
      = new(
          $"Duplicate {nameof(WEmitSectionAtEndAttribute)}",
          $"Container declares duplicate {nameof(WEmitSectionAtEndAttribute)} entries for the same section.");

  public static readonly Rule EMIT_SECTION_NOT_USED_RULE
      = new(
          $"{nameof(WEmitSectionAtEndAttribute)} references an unused section",
          $"Container has {nameof(WEmitSectionAtEndAttribute)} for an unused section.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var emitAttrs = containerSymbol.GetAttributes<WEmitSectionAtEndAttribute>()
                                   .ToArray();

    var usedSections = new HashSet<string>(StringComparer.Ordinal);
    foreach (var member in containerSymbol.TypedSymbol.GetMembers()) {
      if (member is not (IFieldSymbol or IPropertySymbol)) {
        continue;
      }

      var memberSymbol = containerSymbol.GetMember(member);
      if (memberSymbol.HasAttribute<SkipAttribute>()) {
        continue;
      }

      if (memberSymbol.TryGetAttribute<WAddToSectionAttribute>(out var sectionAttr) &&
          !string.IsNullOrWhiteSpace(sectionAttr.Name)) {
        usedSections.Add(sectionAttr.Name);
      }
    }

    var seenEmitSections = new HashSet<string>(StringComparer.Ordinal);
    foreach (var emitAttr in emitAttrs) {
      if (string.IsNullOrWhiteSpace(emitAttr.Name)) {
        containerSymbol.Report(SECTION_NAME_MUST_NOT_BE_EMPTY_RULE);
        continue;
      }

      if (emitAttr.Align == 0) {
        containerSymbol.Report(SECTION_ALIGN_MUST_BE_POSITIVE_RULE);
      }

      if (!seenEmitSections.Add(emitAttr.Name)) {
        containerSymbol.Report(DUPLICATE_EMIT_SECTION_RULE);
        continue;
      }

      if (!usedSections.Contains(emitAttr.Name)) {
        containerSymbol.Report(EMIT_SECTION_NOT_USED_RULE);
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

    if (sectionAttr.Align == 0) {
      memberSymbol.Report(SECTION_ALIGN_MUST_BE_POSITIVE_RULE);
    }
  }
}
