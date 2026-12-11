using System.Collections.Generic;
using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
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

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var hasSwitchOn = memberSymbol.HasAttribute<SwitchOnAttribute>();
    var hasUnionCaseAttr =
        memberSymbol.Symbol.GetAttributes()
                    .Any(a => a.AttributeClass?.IsType<SwitchCaseAttribute>() == true ||
                              a.AttributeClass?.IsType<SwitchDefaultAttribute>() == true);

    if (hasUnionCaseAttr && !hasSwitchOn) {
      memberSymbol.Report(UNION_CASE_REQUIRES_SWITCH_ON_RULE);
      return;
    }

    if (valueMember.MemberType is not IUnionMemberType unionMemberType) {
      return;
    }

    if (unionMemberType.Cases.Count == 0 && unionMemberType.DefaultCase == null) {
      memberSymbol.Report(SWITCH_ON_REQUIRES_UNION_CASE_RULE);
    }

    var seenTags = new HashSet<string>();
    var hasInvalidCase = false;
    var hasNullCaseOnNonNullable = false;
    var hasTagTypeMismatch = false;
    var hasTagOutOfRange = false;
    foreach (var unionCase in unionMemberType.Cases) {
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

      if (unionCase.IsNullCase && !unionMemberType.IsNullable) {
        hasNullCaseOnNonNullable = true;
      }
    }

    if (unionMemberType.DefaultCase is { } defaultCase) {
      if (!defaultCase.IsTargetValid) {
        hasInvalidCase = true;
      }

      if (defaultCase.IsNullCase && !unionMemberType.IsNullable) {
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

    if (unionMemberType.IsTagReadOnly &&
        (memberSymbol.GetContainingType()
                     ?.TypedSymbol.Implements<IBinarySerializable>() ??
         false)) {
      memberSymbol.Report(UNION_TAG_MUST_BE_WRITABLE_FOR_WRITE_RULE);
    }
  }
}

