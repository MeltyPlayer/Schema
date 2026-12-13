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

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var hasSwitchOn = memberSymbol.HasAttribute<SwitchOnAttribute>();
    var hasInlineSwitch = memberSymbol.HasAttribute<SwitchOnElementsAttribute>();
    var hasUnionCaseAttr =
        memberSymbol.Symbol.GetAttributes()
                    .Any(a => a.AttributeClass?.IsType<SwitchCaseAttribute>() == true ||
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
      ValidateCasesAndDefault_(
          memberSymbol,
          inlineSwitch.Cases,
          inlineSwitch.DefaultCase,
          isNullableTarget: seqMember.ElementType.IsNullable,
          allowDefaultNullSkip: inlineSwitch.SizeType != IntegerType.Undefined,
          tagDisplayName: inlineSwitch.TagDisplayName,
          missingCases: inlineSwitch.MissingCases);
      return;
    }

    if (valueMember.MemberType is not IUnionMemberType unionMemberType) {
      return;
    }

    ValidateCasesAndDefault_(
        memberSymbol,
        unionMemberType.Cases,
        unionMemberType.DefaultCase,
        isNullableTarget: unionMemberType.IsNullable,
        tagDisplayName: unionMemberType.TagDisplayName,
        missingCases: unionMemberType.MissingCases);

    if (unionMemberType.IsTagReadOnly &&
        (memberSymbol.GetContainingType()
                     ?.TypedSymbol.Implements<IBinarySerializable>() ??
         false)) {
      memberSymbol.Report(UNION_TAG_MUST_BE_WRITABLE_FOR_WRITE_RULE);
    }
  }

  private static void ValidateCasesAndDefault_(
      IBetterSymbol memberSymbol,
      EquatableArray<UnionCaseModel> cases,
      UnionCaseModel? defaultCase,
      bool isNullableTarget,
      bool allowDefaultNullSkip = false,
      string tagDisplayName = "",
      EquatableArray<string> missingCases = default) {
    if (cases.Count == 0 && defaultCase == null) {
      memberSymbol.Report(SWITCH_ON_REQUIRES_UNION_CASE_RULE);
    }

    var seenTags = new HashSet<string>();
    var hasInvalidCase = false;
    var hasNullCaseOnNonNullable = false;
    var hasTagTypeMismatch = false;
    var hasTagOutOfRange = false;
    foreach (var unionCase in cases) {
      if (unionCase.TagValidationStatus == UnionTagValidationStatus.OUT_OF_RANGE) {
        hasTagOutOfRange = true;
      } else if (unionCase.TagValidationStatus is UnionTagValidationStatus.TYPE_MISMATCH
                                               or UnionTagValidationStatus.NULL_ON_NON_NULLABLE) {
        hasTagTypeMismatch = true;
      }

      if (!seenTags.Add(unionCase.TagLiteral)) {
        memberSymbol.Report(UNION_DUPLICATE_TAG_RULE);
        break;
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

      if (defaultCase.IsNullCase && !isNullableTarget && !allowDefaultNullSkip) {
        hasNullCaseOnNonNullable = true;
      }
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

