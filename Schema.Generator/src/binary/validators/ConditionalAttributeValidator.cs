using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class ConditionalAttributeValidator : IValueMemberValidator {
  public static readonly Rule MULTIPLE_IF_ATTRIBUTES_RULE
      = new(
          "Multiple conditional attributes on member",
          "Member '{0}' cannot combine multiple conditional attributes ([If], [RIf], [RIfNot], [RIfFlag], [RIfNotFlag], [RIfNotEof], [RIfRemainingBytesAtLeast]).");

  public static readonly Rule IF_TARGET_NOT_BOOL_RULE
      = new(
          "[RIf] / [RIfNot] target must be a non-nullable bool",
          "Member '{0}' uses [{1}], whose target member must be a non-nullable bool.");

  public static readonly Rule IF_TARGET_NOT_FLAGGABLE_RULE
      = new(
          "[RIfFlag] target must be an integer or enum",
          "Member '{0}' uses [{1}], whose target member must be an integer or enum type.");

  public static readonly Rule IF_TARGET_NOT_COMPARABLE_RULE
      = new(
          "[RIf] target cannot be compared",
          "Member '{0}' uses [{1}] with a target member whose type does not support constant comparisons.");

  public static readonly Rule IF_ORDERED_COMPARE_ON_BOOL_RULE
      = new(
          "Ordered comparison cannot be used on bool",
          "Member '{0}' cannot use ordered [RIf] comparisons (<, <=, >, >=) on a bool target.");

  public static readonly Rule IF_CONDITION_VALUE_INVALID_RULE
      = new(
          "Invalid conditional comparison or flag value",
          "Member '{0}' specifies an incompatible or out-of-range constant value for [{1}].");

  public static readonly Rule IF_REMAINING_BYTES_MUST_BE_POSITIVE_RULE
      = new(
          $"{nameof(RIfRemainingBytesAtLeastAttribute)} minimum bytes must be positive",
          $"Member '{{0}}' uses {nameof(RIfRemainingBytesAtLeastAttribute)}, whose minimum byte count must be at least 1.");

  public static readonly Rule WHASVALUE_REQUIRES_BOOL_OR_INTEGER_RULE
      = new(
          $"{nameof(WHasValueAttribute)} can only be used on bool or integer",
          $"Member '{{0}}' is not a bool or integer, so it cannot be used with {nameof(WHasValueAttribute)} or {nameof(WIsNullAttribute)}.");

  public static readonly Rule WHASVALUE_TARGET_NOT_NULLABLE_RULE
      = new(
          $"{nameof(WHasValueAttribute)} target must be nullable",
          $"Member '{{0}}' uses [{nameof(WHasValueAttribute)}]/[WIsNull]/[WHasValueFlag]/[WIsNullFlag], whose target member must be a nullable type.");

  public static readonly Rule WHASVALUE_FLAG_REQUIRES_WRITABLE_INTEGER_OR_ENUM_RULE
      = new(
          $"{nameof(WHasValueFlagAttribute)} requires writable integer or enum",
          $"Member '{{0}}' must be a writable, non-nullable integer or enum to use [{nameof(WHasValueFlagAttribute)}] or [{nameof(WIsNullFlagAttribute)}].");

  public static readonly Rule WHASVALUE_FLAG_INVALID_BITMASK_RULE
      = new(
          "Invalid flag bitmask on [WHasValueFlag] / [WIsNullFlag]",
          "Member '{0}' specifies a zero, incompatible, out-of-range, or overlapping flag bitmask on [{nameof(WHasValueFlagAttribute)}] / [{nameof(WIsNullFlagAttribute)}].");

  public static readonly Rule NULLIF_REQUIRES_NULLABLE_RULE
      = new(
          $"{nameof(NullIfAttribute)} requires a nullable type",
          $"Member '{{0}}' must be a nullable scalar, enum, or bool to use {nameof(NullIfAttribute)}.");

  public static readonly Rule NULLIF_UNSUPPORTED_TARGET_RULE
      = new(
          $"{nameof(NullIfAttribute)} unsupported target type",
          $"Member '{{0}}' uses {nameof(NullIfAttribute)} on an unsupported type or attribute combination.");

  public static readonly Rule NULLIF_INVALID_SENTINEL_RULE
      = new(
          $"{nameof(NullIfAttribute)} invalid sentinel configuration",
          $"Member '{{0}}' has an invalid, out-of-range, or missing Sentinel value for {nameof(NullIfAttribute)}.");

  public static readonly Rule CONDITIONAL_CANNOT_COMBINE_WITH_WRITE_ATTRIBUTE_RULE
      = new(
          "Conditional attributes cannot combine with computed write attributes",
          "Member '{0}' cannot combine conditional or [NullIf] attributes ([If], [RIf], [RIfNot], [RIfFlag], [RIfNotFlag], [RIfNotEof], [RIfRemainingBytesAtLeast], [NullIf]) with computed write attributes ([WElementCountOf], [WCharCountOf], [WSequenceByteCountOf], [WSizeOfMember], [WSizeOfStream], [WPointerTo], [WPointerToOrNull], [WHasValue], [WIsNull], [WHasValueFlag], [WIsNullFlag]).");

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? memberTypeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    var status = boundAttributes.GetIfValidationStatus(out var attrName);
    switch (status) {
      case IfValidationStatus.MULTIPLE_IF_ATTRIBUTES:
        memberSymbol.Report(MULTIPLE_IF_ATTRIBUTES_RULE);
        break;
      case IfValidationStatus.TARGET_NOT_BOOL:
        ReportWithAttr_(memberSymbol, IF_TARGET_NOT_BOOL_RULE, attrName ?? nameof(RIfNotAttribute));
        break;
      case IfValidationStatus.TARGET_NOT_FLAGGABLE:
        ReportWithAttr_(memberSymbol, IF_TARGET_NOT_FLAGGABLE_RULE, attrName ?? nameof(RIfFlagAttribute));
        break;
      case IfValidationStatus.TARGET_NOT_COMPARABLE:
        ReportWithAttr_(memberSymbol, IF_TARGET_NOT_COMPARABLE_RULE, attrName ?? nameof(RIfAttribute));
        break;
      case IfValidationStatus.ORDERED_COMPARE_ON_BOOL:
        memberSymbol.Report(IF_ORDERED_COMPARE_ON_BOOL_RULE);
        break;
      case IfValidationStatus.INCOMPATIBLE_ENUM_TYPE:
      case IfValidationStatus.INVALID_VALUE:
      case IfValidationStatus.VALUE_OUT_OF_RANGE:
      case IfValidationStatus.UNDEFINED_IMMEDIATE_TYPE: {
        var hasTypeSyntaxIf =
            memberSymbol.Symbol
                        .GetAttributeData<IfAttribute>()
                        .Any(a => WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
                                 a,
                                 out _));
        if (!hasTypeSyntaxIf) {
          ReportWithAttr_(memberSymbol, IF_CONDITION_VALUE_INVALID_RULE, attrName ?? nameof(RIfAttribute));
        }
        break;
      }
    }

    var remBytesAttr = memberSymbol.GetAttribute<RIfRemainingBytesAtLeastAttribute>();
    if (remBytesAttr is { MinBytes: 0 }) {
      memberSymbol.Report(IF_REMAINING_BYTES_MUST_BE_POSITIVE_RULE);
    }

    var hasMemberOrImmediateConditional =
        memberSymbol.HasAttribute<IfAttribute>() ||
        memberSymbol.HasAttribute<RIfAttribute>() ||
        memberSymbol.HasAttribute<RIfNotAttribute>() ||
        memberSymbol.HasAttribute<RIfFlagAttribute>() ||
        memberSymbol.HasAttribute<RIfNotFlagAttribute>();
    var endGuardCount =
        (memberSymbol.HasAttribute<RIfNotEofAttribute>() ? 1 : 0) +
        (remBytesAttr != null ? 1 : 0);
    if ((hasMemberOrImmediateConditional && endGuardCount > 0) ||
        endGuardCount > 1) {
      memberSymbol.Report(MULTIPLE_IF_ATTRIBUTES_RULE);
    }

    var hasAnyConditional = hasMemberOrImmediateConditional || endGuardCount > 0;
    var hasNullIf = memberSymbol.HasAttribute<NullIfAttribute>();
    if (hasAnyConditional && hasNullIf) {
      memberSymbol.Report(NULLIF_UNSUPPORTED_TARGET_RULE);
    }

    var hasComputedWrite =
        memberSymbol.HasAttribute<WElementCountOfAttribute>() ||
        memberSymbol.HasAttribute<WCharCountOfAttribute>() ||
        memberSymbol.HasAttribute<WSequenceByteCountOfAttribute>() ||
        memberSymbol.HasAttribute<WStringByteCountOfAttribute>() ||
        memberSymbol.HasAttribute<WSizeOfMemberAttribute>() ||
        memberSymbol.HasAttribute<WSizeOfStreamAttribute>() ||
        memberSymbol.HasAttribute<WSizeOfBasePositionScopeAttribute>() ||
        memberSymbol.HasAttribute<WPointerToAttribute>() ||
        memberSymbol.HasAttribute<WPointerToOrNullAttribute>() ||
        memberSymbol.HasAttribute<WHasValueAttribute>() ||
        memberSymbol.HasAttribute<WIsNullAttribute>() ||
        memberSymbol.HasAttribute<WHasValueFlagAttribute>() ||
        memberSymbol.HasAttribute<WIsNullFlagAttribute>() ||
        memberSymbol.HasAttribute<WChecksumAttribute>();
    if ((hasAnyConditional || hasNullIf) && hasComputedWrite) {
      memberSymbol.Report(CONDITIONAL_CANNOT_COMBINE_WITH_WRITE_ATTRIBUTE_RULE);
    }

    if (memberSymbol.HasAttribute<WHasValueAttribute>() ||
        memberSymbol.HasAttribute<WIsNullAttribute>()) {
      if (memberTypeInfo is not (IIntegerTypeInfo or IBoolTypeInfo) ||
          memberTypeInfo.IsNullable ||
          memberTypeInfo is IIntegerTypeInfo {
              IntegerType: IntegerType.Undefined
          }) {
        memberSymbol.Report(WHASVALUE_REQUIRES_BOOL_OR_INTEGER_RULE);
      }

      foreach (var target in boundAttributes.GetHasValues()) {
        if (!target.Member.IsNullable) {
          memberSymbol.Report(WHASVALUE_TARGET_NOT_NULLABLE_RULE);
          break;
        }
      }
    }

    if (memberSymbol.HasAttribute<WHasValueFlagAttribute>() ||
        memberSymbol.HasAttribute<WIsNullFlagAttribute>()) {
      boundAttributes.GetHasValueFlags(
          memberTypeInfo,
          valueMember.MemberType,
          out var flagStatus);
      switch (flagStatus) {
        case HasValueFlagValidationStatus.REQUIRES_INTEGER_OR_ENUM:
        case HasValueFlagValidationStatus.CANNOT_BE_READONLY:
          memberSymbol.Report(WHASVALUE_FLAG_REQUIRES_WRITABLE_INTEGER_OR_ENUM_RULE);
          break;
        case HasValueFlagValidationStatus.TARGET_NOT_NULLABLE:
          memberSymbol.Report(WHASVALUE_TARGET_NOT_NULLABLE_RULE);
          break;
        case HasValueFlagValidationStatus.INCOMPATIBLE_ENUM_TYPE:
        case HasValueFlagValidationStatus.INVALID_FLAG_VALUE:
        case HasValueFlagValidationStatus.FLAG_OUT_OF_RANGE:
        case HasValueFlagValidationStatus.ZERO_FLAG_VALUE:
        case HasValueFlagValidationStatus.OVERLAPPING_FLAG_BITS:
          memberSymbol.Report(WHASVALUE_FLAG_INVALID_BITMASK_RULE);
          break;
      }
    }

    if (hasNullIf) {
      boundAttributes.GetNullIf(
          memberTypeInfo,
          valueMember.MemberType,
          out var nullIfStatus);
      switch (nullIfStatus) {
        case NullIfValidationStatus.REQUIRES_NULLABLE_TYPE:
          memberSymbol.Report(NULLIF_REQUIRES_NULLABLE_RULE);
          break;
        case NullIfValidationStatus.UNSUPPORTED_TARGET_TYPE:
          memberSymbol.Report(NULLIF_UNSUPPORTED_TARGET_RULE);
          break;
        case NullIfValidationStatus.ORDERED_COMPARE_UNSUPPORTED:
        case NullIfValidationStatus.REQUIRES_SENTINEL:
        case NullIfValidationStatus.INCOMPATIBLE_ENUM_TYPE:
        case NullIfValidationStatus.INVALID_VALUE:
        case NullIfValidationStatus.VALUE_OUT_OF_RANGE:
          memberSymbol.Report(NULLIF_INVALID_SENTINEL_RULE);
          break;
      }
    }
  }

  private static void ReportWithAttr_(
      IBetterSymbol memberSymbol,
      Rule rule,
      string attrName)
    => memberSymbol.ReportDiagnosticModel(DiagnosticModel.Create(
        rule.DiagnosticDescriptor,
        memberSymbol.Symbol.Locations.FirstOrDefault(),
        memberSymbol.Name,
        attrName));
}
