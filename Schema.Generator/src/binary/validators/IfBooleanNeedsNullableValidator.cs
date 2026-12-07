using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class IfBooleanNeedsNullableValidator
    : IValueMemberValidator {
  public static readonly Rule IF_BOOLEAN_NEEDS_NULLABLE_TYPE
      = new(
          $"{nameof(IfBooleanAttribute)} needs nullable type",
          $"Member '{{0}}' must be a nullable type to use {nameof(IfBooleanAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember) {
    if (!(typeInfo?.IsNullable ?? false) &&
        (memberSymbol.HasAttribute<IfBooleanAttribute>() ||
         memberSymbol.HasAttribute<RIfBooleanAttribute>())) {
      memberSymbol.Report(IF_BOOLEAN_NEEDS_NULLABLE_TYPE);
    }
  }
}