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
          "Member '{0}' cannot combine multiple conditional attributes ([If], [RIf], [RIfNot], [RIfFlag]).");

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

  public static readonly Rule WHASVALUE_REQUIRES_BOOL_OR_INTEGER_RULE
      = new(
          $"{nameof(WHasValueAttribute)} can only be used on bool or integer",
          $"Member '{{0}}' is not a bool or integer, so it cannot be used with {nameof(WHasValueAttribute)}.");

  public static readonly Rule WHASVALUE_TARGET_NOT_NULLABLE_RULE
      = new(
          $"{nameof(WHasValueAttribute)} target must be nullable",
          $"Member '{{0}}' uses {nameof(WHasValueAttribute)}, whose target member must be a nullable type.");

  public static readonly Rule CONDITIONAL_CANNOT_COMBINE_WITH_WRITE_ATTRIBUTE_RULE
      = new(
          "Conditional attributes cannot combine with computed write attributes",
          "Member '{0}' cannot combine conditional attributes ([If], [RIf], [RIfNot], [RIfFlag]) with computed write attributes ([WElementCountOf], [WCharCountOf], [WSequenceByteCountOf], [WSizeOfMember], [WSizeOfStream], [WPointerTo], [WPointerToOrNull], [WHasValue]).");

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

    var hasConditional =
        memberSymbol.HasAttribute<IfAttribute>() ||
        memberSymbol.HasAttribute<RIfAttribute>() ||
        memberSymbol.HasAttribute<RIfNotAttribute>() ||
        memberSymbol.HasAttribute<RIfFlagAttribute>();
    if (hasConditional && memberSymbol.HasAttribute<RIfNotEofAttribute>()) {
      memberSymbol.Report(MULTIPLE_IF_ATTRIBUTES_RULE);
    }
    var hasAnyConditional =
        hasConditional || memberSymbol.HasAttribute<RIfNotEofAttribute>();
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
        memberSymbol.HasAttribute<WChecksumAttribute>();
    if (hasAnyConditional && hasComputedWrite) {
      memberSymbol.Report(CONDITIONAL_CANNOT_COMBINE_WITH_WRITE_ATTRIBUTE_RULE);
    }

    if (memberSymbol.HasAttribute<WHasValueAttribute>()) {
      if (memberTypeInfo is not (IIntegerTypeInfo or IBoolTypeInfo) ||
          memberTypeInfo.IsNullable ||
          memberTypeInfo is IIntegerTypeInfo {
              IntegerType: IntegerType.Undefined
          }) {
        memberSymbol.Report(WHASVALUE_REQUIRES_BOOL_OR_INTEGER_RULE);
      }

      foreach (var target in boundAttributes.GetHasValues()) {
        if (!target.IsNullable) {
          memberSymbol.Report(WHASVALUE_TARGET_NOT_NULLABLE_RULE);
          break;
        }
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
