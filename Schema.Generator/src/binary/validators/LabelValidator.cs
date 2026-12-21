using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class LabelValidator
    : IContainerValidator, IValueMemberValidator {
  public static readonly Rule LABEL_NAME_MUST_NOT_BE_EMPTY_RULE
      = new(
          "Label name must not be empty",
          "Member '{0}' has a label attribute with an empty or invalid key.");

  public static readonly Rule DUPLICATE_MARK_LABEL_RULE
      = new(
          $"Duplicate {nameof(WMarkLabelAttribute)}",
          $"Container declares duplicate {nameof(WMarkLabelAttribute)} entries for the same label.");

  public static readonly Rule MISSING_MARK_LABEL_RULE
      = new(
          $"Missing {nameof(WMarkLabelAttribute)} for pointer",
          $"Container '{{0}}' references label '{{1}}' (from '{{2}}') without a matching {nameof(WMarkLabelAttribute)} in scope.");

  public static readonly Rule POINTER_TO_CONDITIONAL_LABEL_RULE
      = new(
          "Non-nullable pointer targets conditional label",
          $"Member '{{0}}' references conditional label '{{1}}' without a nullable pointer attribute. Use {nameof(WPointerToLabelOrNullAttribute)} or {nameof(WPointerToOrNullAttribute)} instead.");

  public static readonly Rule MARK_LABEL_INVALID_MEMBER_RULE
      = new(
          $"{nameof(WMarkLabelAttribute)} cannot be placed on skipped or non-write member",
          $"Member '{{0}}' cannot use {nameof(WMarkLabelAttribute)} because it is ignored, injected, chunked, or not a serialized/write member.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var seenLabels = new HashSet<string>(StringComparer.Ordinal);
    foreach (var member in containerSymbol.TypedSymbol.GetInstanceMembers()) {
      if (member is not (IFieldSymbol or IPropertySymbol or IMethodSymbol) ||
          member is IPropertySymbol { IsIndexer: true }) {
        continue;
      }

      var labelAttrs = member.GetAttributeData<WMarkLabelAttribute>().ToArray();
      if (labelAttrs.Length == 0) {
        continue;
      }

      var memberBetter = containerSymbol.GetMember(member);
      var isInvalidMember =
          memberBetter.HasAttribute<IgnoreAttribute>() ||
          member.HasAttribute<InjectFromContextAttribute>() ||
          member.HasAttribute<ChunkCaseAttribute>() ||
          member.HasAttribute<ChunkDefaultAttribute>() ||
          (member is IMethodSymbol && !memberBetter.HasAttribute<WLogicAttribute>());
      if (isInvalidMember) {
        memberBetter.Report(MARK_LABEL_INVALID_MEMBER_RULE);
      }

      foreach (var labelAttr in labelAttrs) {
        if (!SchemaKeyParser.TryParseMarkLabelAttribute(labelAttr, out var labelKey)) {
          memberBetter.Report(LABEL_NAME_MUST_NOT_BE_EMPTY_RULE);
          continue;
        }

        if (!seenLabels.Add(labelKey.CanonicalKey)) {
          memberBetter.Report(DUPLICATE_MARK_LABEL_RULE);
        }
      }
    }
  }

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (boundAttributes.GetKeyedPointer() is {
            TargetKind: KeyedPointerTargetKind.LABEL,
            HasInvalidTargetKey: true
        }) {
      memberSymbol.Report(LABEL_NAME_MUST_NOT_BE_EMPTY_RULE);
    }

    foreach (var attrData in memberSymbol.Symbol.GetAttributes()) {
      var cls = attrData.AttributeClass;
      if (cls == null) {
        continue;
      }

      if (cls.IsAttribute<WPointerToAttribute>() ||
          cls.IsAttribute<WPointerToOrNullAttribute>() ||
          cls.IsAttribute<WPointerToLabelAttribute>() ||
          cls.IsAttribute<WPointerToLabelOrNullAttribute>() ||
          cls.IsAttribute<WPointerToDeferredAttribute>() ||
          cls.IsAttribute<WPointerToDeferredOrNullAttribute>() ||
          cls.IsAttribute<PointersToElementsAttribute>() ||
          cls.IsAttribute<PointersToElementsOrNullAttribute>()) {
        SchemaKeyParser.TryParseBaseLabelNamedArg(
            attrData,
            out _,
            out _,
            out var hasInvalidBaseLabel);
        if (hasInvalidBaseLabel) {
          memberSymbol.Report(LABEL_NAME_MUST_NOT_BE_EMPTY_RULE);
        }
      }
    }
  }
}

