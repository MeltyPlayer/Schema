using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class UnionValidator : IValueMemberValidator {
  public static readonly Rule SWITCH_ON_REQUIRES_UNION_CASE_RULE
      = new(
          $"{nameof(SwitchOnAttribute)} requires at least one {nameof(SwitchCaseAttribute)}",
          $"Member '{{0}}' has {nameof(SwitchOnAttribute)} but no {nameof(SwitchCaseAttribute)} entries.");

  public static readonly Rule UNION_CASE_REQUIRES_SWITCH_ON_RULE
      = new(
          $"{nameof(SwitchCaseAttribute)} requires {nameof(SwitchOnAttribute)}",
          $"Member '{{0}}' has {nameof(SwitchCaseAttribute)} without {nameof(SwitchOnAttribute)}.");

  public static readonly Rule UNION_DUPLICATE_TAG_RULE
      = new(
          $"Duplicate {nameof(SwitchCaseAttribute)} tag value",
          $"Member '{{0}}' defines multiple {nameof(SwitchCaseAttribute)} cases for the same tag value.");

  public static readonly Rule UNION_CASE_TARGET_TYPE_INVALID_RULE
      = new(
          $"Invalid {nameof(SwitchCaseAttribute)} target type",
          $"Member '{{0}}' has a {nameof(SwitchCaseAttribute)} whose target type is not an instantiable compatible binary schema type.");

  public static readonly Rule UNION_NULL_CASE_REQUIRES_NULLABLE_MEMBER_RULE
      = new(
          $"Null {nameof(SwitchCaseAttribute)} requires a nullable member",
          $"Member '{{0}}' must be nullable to use a null {nameof(SwitchCaseAttribute)}.");

  public static readonly Rule UNION_TAG_MUST_BE_WRITABLE_FOR_WRITE_RULE
      = new(
          $"{nameof(SwitchOnAttribute)} tag member must be writable",
          $"Member '{{0}}' uses {nameof(SwitchOnAttribute)} in an {nameof(IBinarySerializable)} type, so its tag member must be settable.");

  public static readonly Rule UNION_CASE_TAG_TYPE_MISMATCH_RULE
      = new(
          $"{nameof(SwitchCaseAttribute)} tag type does not match {nameof(SwitchOnAttribute)} member type",
          $"Member '{{0}}' has a {nameof(SwitchCaseAttribute)} whose tag value type does not match the [SwitchOn] member's type.");

  public static readonly Rule UNION_CASE_TAG_OUT_OF_RANGE_RULE
      = new(
          $"{nameof(SwitchCaseAttribute)} tag value is out of range for {nameof(SwitchOnAttribute)} member type",
          $"Member '{{0}}' has a {nameof(SwitchCaseAttribute)} whose tag value is outside the range of the [SwitchOn] member's integer type.");

  public static readonly Rule SWITCH_ON_INVALID_TAG_TYPE_RULE
      = new(
          $"Invalid {nameof(SwitchOnAttribute)} tag type",
          $"Member '{{0}}' switches on an unsupported tag type (use an integral, bool, char, string, or enum type).");

  public static readonly Rule INLINE_SWITCH_REQUIRES_SEQUENCE_RULE
      = new(
          $"{nameof(SwitchOnElementsAttribute)} requires a sequence member",
          $"Member '{{0}}' has {nameof(SwitchOnElementsAttribute)} on a non-sequence member.");

  public static readonly Rule INLINE_SWITCH_CANNOT_COMBINE_WITH_SWITCH_ON_RULE
      = new(
          $"{nameof(SwitchOnElementsAttribute)} cannot combine with {nameof(SwitchOnAttribute)}",
          $"Member '{{0}}' cannot combine {nameof(SwitchOnElementsAttribute)} with {nameof(SwitchOnAttribute)}.");

  public static readonly Rule INLINE_SWITCH_INVALID_END_TAG_RULE
      = new(
          $"Invalid {nameof(SwitchOnElementsAttribute)} EndTag",
          $"Member '{{0}}' specifies an EndTag on {nameof(SwitchOnElementsAttribute)} whose type or range does not match the tag type.");

  public static readonly Rule INLINE_SWITCH_INVALID_TAG_TYPE_RULE
      = new(
          $"Invalid {nameof(SwitchOnElementsAttribute)} tag type",
          $"Member '{{0}}' specifies an unsupported or Undefined tag type on {nameof(SwitchOnElementsAttribute)}.");

  public static readonly Rule UNION_MISSING_CASE_RULE
      = new(
          $"Exhaustive {nameof(SwitchOnAttribute)}/{nameof(SwitchOnElementsAttribute)} tag has unhandled cases",
          $"Member '{{0}}' switches on '{{1}}' without [{nameof(SwitchDefaultAttribute)}] and does not handle: {{2}}.");

  public static readonly Rule UNION_SWITCH_CASE_EMPTY_TAGS_RULE
      = new(
          $"{nameof(SwitchCaseAttribute)} requires at least one tag value",
          $"Member '{{0}}' has a {nameof(SwitchCaseAttribute)} with no tag values.");

  public static readonly Rule UNION_CASE_RANGE_UNSUPPORTED_TAG_TYPE_RULE
      = new(
          $"{nameof(SwitchCaseRangeAttribute)} requires an integral, char, or enum tag type",
          $"Member '{{0}}' uses {nameof(SwitchCaseRangeAttribute)} with an unsupported tag type.");

  public static readonly Rule UNION_CASE_RANGE_REVERSED_RULE
      = new(
          $"{nameof(SwitchCaseRangeAttribute)} start tag exceeds end tag",
          $"Member '{{0}}' has a {nameof(SwitchCaseRangeAttribute)} whose StartTagValue is greater than EndTagValue.");

  public static readonly Rule UNION_OVERLAPPING_TAG_RANGE_RULE
      = new(
          $"Overlapping {nameof(SwitchCaseRangeAttribute)} or {nameof(SwitchCaseAttribute)} tag values",
          $"Member '{{0}}' defines overlapping tag ranges or a {nameof(SwitchCaseAttribute)} value contained inside a {nameof(SwitchCaseRangeAttribute)}.");

  public static readonly Rule UNION_SWITCH_TAG_TYPE_MISMATCH_RULE
      = new(
          $"[{nameof(SwitchTagAttribute)}] type is incompatible with switch tag",
          $"Member '{{0}}' dispatches to a case type whose [{nameof(SwitchTagAttribute)}] member is incompatible with the switch tag type.");

  public static readonly Rule UNION_IGNORED_TAG_NOT_SUPPORTED_IN_READ_NEW_RULE
      = new(
          $"Computed [{nameof(IgnoreAttribute)}] tag on {nameof(SwitchOnAttribute)} is not supported with ReadNew constructor/init construction",
          $"Member '{{0}}' switches on an [{nameof(IgnoreAttribute)}] member inside a type using ReadNew constructor/init construction.");

  public static readonly Rule INLINE_SWITCH_PEEK_TAG_SIZE_TYPE_CONFLICT_RULE
      = new(
          $"{nameof(SwitchOnElementsAttribute)}.{nameof(SwitchOnElementsAttribute.PeekTag)} cannot combine with {nameof(SwitchOnElementsAttribute.SizeType)}",
          $"Member '{{0}}' cannot set {nameof(SwitchOnElementsAttribute.PeekTag)} = true together with {nameof(SwitchOnElementsAttribute.SizeType)}.");

  public static readonly Rule INLINE_SWITCH_PEEK_TAG_NULL_CASE_RULE
      = new(
          $"{nameof(SwitchOnElementsAttribute)}.{nameof(SwitchOnElementsAttribute.PeekTag)} cannot map to null case",
          $"Member '{{0}}' sets {nameof(SwitchOnElementsAttribute.PeekTag)} = true and cannot have a null {nameof(SwitchCaseAttribute)} or {nameof(SwitchDefaultAttribute)}.");

  public static readonly Rule INLINE_SWITCH_RANGE_WITHOUT_WRITABLE_TAG_RULE
      = new(
          $"{nameof(SwitchCaseRangeAttribute)} on {nameof(IBinarySerializable)} {nameof(SwitchOnElementsAttribute)} requires {nameof(SwitchOnElementsAttribute.PeekTag)} = true or [{nameof(SwitchTagAttribute)}]",
          $"Member '{{0}}' uses {nameof(SwitchCaseRangeAttribute)} on a writable {nameof(SwitchOnElementsAttribute)} without {nameof(SwitchOnElementsAttribute.PeekTag)} = true or a readable [{nameof(SwitchTagAttribute)}] member on the target case type.");

  public static readonly Rule INLINE_SWITCH_PEEK_END_TAG_REQUIRES_END_TAG_RULE
      = new(
          $"{nameof(SwitchOnElementsAttribute)}.{nameof(SwitchOnElementsAttribute.PeekEndTag)} requires {nameof(SwitchOnElementsAttribute.EndTag)}",
          $"Member '{{0}}' sets {nameof(SwitchOnElementsAttribute.PeekEndTag)} = true without specifying {nameof(SwitchOnElementsAttribute.EndTag)}.");

  public static readonly Rule INLINE_SWITCH_PEEK_END_TAG_INCLUDES_SIZE_CONFLICT_RULE
      = new(
          $"{nameof(SwitchOnElementsAttribute)}.{nameof(SwitchOnElementsAttribute.PeekEndTag)} cannot combine with {nameof(SwitchOnElementsAttribute.EndTagIncludesSize)}",
          $"Member '{{0}}' cannot set {nameof(SwitchOnElementsAttribute.PeekEndTag)} = true together with {nameof(SwitchOnElementsAttribute.EndTagIncludesSize)} = true.");

  public static readonly Rule INLINE_SWITCH_REVERSE_BYTES_REQUIRES_FIXED_STRING_TAG_RULE
      = new(
          $"{nameof(SwitchOnElementsAttribute)}.{nameof(SwitchOnElementsAttribute.ReverseBytes)} requires fixed-length string tags",
          $"Member '{{0}}' sets {nameof(SwitchOnElementsAttribute.ReverseBytes)} = true, which requires string tags with {nameof(SwitchOnElementsAttribute.TagCharCount)} > 0.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var hasSwitchOn = memberSymbol.HasAttribute<SwitchOnAttribute>();
    var hasInlineSwitch = memberSymbol.HasAttribute<SwitchOnElementsAttribute>();
    var hasUnionCaseAttr =
        memberSymbol.Symbol.GetAttributes()
                    .Any(a => a.AttributeClass?.IsType<SwitchCaseAttribute>() == true ||
                              a.AttributeClass?.IsType<SwitchCaseRangeAttribute>() == true ||
                              a.AttributeClass?.IsType<SwitchDefaultAttribute>() == true);

    if (hasSwitchOn && hasInlineSwitch) {
      memberSymbol.Report(INLINE_SWITCH_CANNOT_COMBINE_WITH_SWITCH_ON_RULE);
      return;
    }

    if (hasInlineSwitch && memberTypeInfo is not ISequenceTypeInfo) {
      memberSymbol.Report(INLINE_SWITCH_REQUIRES_SEQUENCE_RULE);
      return;
    }

    if (hasUnionCaseAttr && !hasSwitchOn && !hasInlineSwitch) {
      memberSymbol.Report(UNION_CASE_REQUIRES_SWITCH_ON_RULE);
      return;
    }

    if (valueMember.MemberType is ISequenceMemberType {
            SwitchOnElements: { } inlineSwitch
        } seqMember) {
      if (inlineSwitch.HasInvalidTagType) {
        memberSymbol.Report(INLINE_SWITCH_INVALID_TAG_TYPE_RULE);
      }
      if (inlineSwitch.HasInvalidEndTag) {
        memberSymbol.Report(INLINE_SWITCH_INVALID_END_TAG_RULE);
      }
      if (inlineSwitch.HasPeekTagWithSizeType) {
        memberSymbol.Report(INLINE_SWITCH_PEEK_TAG_SIZE_TYPE_CONFLICT_RULE);
      }
      if (inlineSwitch.HasPeekTagWithNullCase) {
        memberSymbol.Report(INLINE_SWITCH_PEEK_TAG_NULL_CASE_RULE);
      }
      if (inlineSwitch.HasRangeWithoutWritableTagOnWrite) {
        memberSymbol.Report(INLINE_SWITCH_RANGE_WITHOUT_WRITABLE_TAG_RULE);
      }
      if (inlineSwitch.HasPeekEndTagWithoutEndTag) {
        memberSymbol.Report(INLINE_SWITCH_PEEK_END_TAG_REQUIRES_END_TAG_RULE);
      }
      if (inlineSwitch.HasPeekEndTagWithEndTagIncludesSize) {
        memberSymbol.Report(INLINE_SWITCH_PEEK_END_TAG_INCLUDES_SIZE_CONFLICT_RULE);
      }
      if (inlineSwitch.HasInvalidReverseBytes) {
        memberSymbol.Report(INLINE_SWITCH_REVERSE_BYTES_REQUIRES_FIXED_STRING_TAG_RULE);
      }
      ValidateCasesAndDefault_(
          memberSymbol,
          inlineSwitch.Cases,
          inlineSwitch.DefaultCase,
          isNullableTarget: seqMember.ElementType.IsNullable,
          allowDefaultNullSkip: inlineSwitch.SizeType != IntegerType.Undefined && !inlineSwitch.PeekTag,
          tagDisplayName: inlineSwitch.TagDisplayName,
          missingCases: inlineSwitch.MissingCases,
          hasOverlappingTagRanges: inlineSwitch.HasOverlappingTagRanges);
      return;
    }

    if (valueMember.MemberType is not IUnionMemberType unionMemberType) {
      return;
    }

    if (unionMemberType is UnionMemberType { HasInvalidTagType: true }) {
      memberSymbol.Report(SWITCH_ON_INVALID_TAG_TYPE_RULE);
    }

    ValidateCasesAndDefault_(
        memberSymbol,
        unionMemberType.Cases,
        unionMemberType.DefaultCase,
        isNullableTarget: unionMemberType.IsNullable,
        tagDisplayName: unionMemberType.TagDisplayName,
        missingCases: unionMemberType.MissingCases,
        hasOverlappingTagRanges: unionMemberType.HasOverlappingTagRanges);

    if (unionMemberType.IsTagReadOnly &&
        !unionMemberType.IsTagIgnored &&
        (memberSymbol.GetContainingType()
                     ?.TypedSymbol.Implements<IBinarySerializable>() ??
         false)) {
      memberSymbol.Report(UNION_TAG_MUST_BE_WRITABLE_FOR_WRITE_RULE);
    }

    if (unionMemberType.IsTagIgnored &&
        unionMemberType.AccessChainToTag.ParentScopeHops == 0 &&
        memberSymbol.GetContainingType()?.TypedSymbol is { } containingNamed &&
        containingNamed.IsBinaryDeserializable() &&
        parser.ReadNewParser.AnalyzePreMemberParse(containingNamed).UsesReadNewConstruction) {
      memberSymbol.Report(UNION_IGNORED_TAG_NOT_SUPPORTED_IN_READ_NEW_RULE);
    }
  }

  private static void ValidateCasesAndDefault_(
      IBetterSymbol memberSymbol,
      EquatableArray<UnionCaseModel> cases,
      UnionCaseModel? defaultCase,
      bool isNullableTarget,
      bool allowDefaultNullSkip = false,
      string tagDisplayName = "",
      EquatableArray<string> missingCases = default,
      bool hasOverlappingTagRanges = false) {
    if (cases.Count == 0 && defaultCase == null) {
      memberSymbol.Report(SWITCH_ON_REQUIRES_UNION_CASE_RULE);
    }

    var seenTags = new HashSet<string>();
    var hasDuplicatePointTag = false;
    var hasInvalidCase = false;
    var hasNullCaseOnNonNullable = false;
    var hasTagTypeMismatch = false;
    var hasTagOutOfRange = false;
    var hasEmptyTagList = false;
    var hasUnsupportedRangeTagType = false;
    var hasReversedRange = false;
    var hasSwitchTagTypeMismatch = false;

    void CheckTagValidationStatus(UnionTagValidationStatus status) {
      if (status == UnionTagValidationStatus.OUT_OF_RANGE) {
        hasTagOutOfRange = true;
      } else if (status is UnionTagValidationStatus.TYPE_MISMATCH
                       or UnionTagValidationStatus.NULL_ON_NON_NULLABLE) {
        hasTagTypeMismatch = true;
      }
    }

    foreach (var unionCase in cases) {
      if (unionCase.HasEmptyTagList) {
        hasEmptyTagList = true;
      }
      if (unionCase.HasUnsupportedRangeTagType) {
        hasUnsupportedRangeTagType = true;
      }
      if (unionCase.IsRangeReversed) {
        hasReversedRange = true;
      }
      if (unionCase.HasSwitchTagTypeMismatch) {
        hasSwitchTagTypeMismatch = true;
      }

      CheckTagValidationStatus(unionCase.TagValidationStatus);
      foreach (var extraStatus in unionCase.AdditionalTagValidationStatuses) {
        CheckTagValidationStatus(extraStatus);
      }

      if (!unionCase.HasEmptyTagList && !unionCase.IsRange) {
        if (!seenTags.Add(unionCase.TagLiteral)) {
          hasDuplicatePointTag = true;
        }
        foreach (var extraTag in unionCase.AdditionalTagLiterals) {
          if (!seenTags.Add(extraTag)) {
            hasDuplicatePointTag = true;
          }
        }
      }

      if (!unionCase.IsTargetValid) {
        hasInvalidCase = true;
      }

      if (unionCase.IsNullCase && !isNullableTarget) {
        hasNullCaseOnNonNullable = true;
      }
    }

    if (defaultCase != null) {
      if (!defaultCase.IsTargetValid) {
        hasInvalidCase = true;
      }

      if (defaultCase.HasSwitchTagTypeMismatch) {
        hasSwitchTagTypeMismatch = true;
      }

      if (defaultCase.IsNullCase && !isNullableTarget && !allowDefaultNullSkip) {
        hasNullCaseOnNonNullable = true;
      }
    }

    if (hasDuplicatePointTag) {
      memberSymbol.Report(UNION_DUPLICATE_TAG_RULE);
    }

    if (hasOverlappingTagRanges) {
      memberSymbol.Report(UNION_OVERLAPPING_TAG_RANGE_RULE);
    }

    if (hasEmptyTagList) {
      memberSymbol.Report(UNION_SWITCH_CASE_EMPTY_TAGS_RULE);
    }

    if (hasUnsupportedRangeTagType) {
      memberSymbol.Report(UNION_CASE_RANGE_UNSUPPORTED_TAG_TYPE_RULE);
    }

    if (hasReversedRange) {
      memberSymbol.Report(UNION_CASE_RANGE_REVERSED_RULE);
    }

    if (hasSwitchTagTypeMismatch) {
      memberSymbol.Report(UNION_SWITCH_TAG_TYPE_MISMATCH_RULE);
    }

    if (hasInvalidCase) {
      memberSymbol.Report(UNION_CASE_TARGET_TYPE_INVALID_RULE);
    }

    if (hasNullCaseOnNonNullable) {
      memberSymbol.Report(UNION_NULL_CASE_REQUIRES_NULLABLE_MEMBER_RULE);
    }

    if (hasTagTypeMismatch) {
      memberSymbol.Report(UNION_CASE_TAG_TYPE_MISMATCH_RULE);
    }

    if (hasTagOutOfRange) {
      memberSymbol.Report(UNION_CASE_TAG_OUT_OF_RANGE_RULE);
    }

    if (!missingCases.IsEmpty) {
      var location = memberSymbol.Symbol.Locations.FirstOrDefault() ?? Location.None;
      memberSymbol.ReportDiagnosticModel(
          DiagnosticModel.Create(
              UNION_MISSING_CASE_RULE.DiagnosticDescriptor,
              location,
              memberSymbol.Name,
              tagDisplayName,
              string.Join(", ", missingCases)));
    }
  }
}

