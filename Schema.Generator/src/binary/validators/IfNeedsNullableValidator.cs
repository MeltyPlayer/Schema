using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class IfNeedsNullableValidator
    : IValueMemberValidator {
  public static readonly Rule IF_NEEDS_NULLABLE_TYPE
      = new(
          $"{nameof(IfAttribute)} needs nullable type",
          $"Member '{{0}}' must be a nullable type to use {nameof(IfAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (!(typeInfo?.IsNullable ?? false) &&
        (memberSymbol.HasAttribute<IfAttribute>() ||
         memberSymbol.HasAttribute<RIfAttribute>() ||
         memberSymbol.HasAttribute<RIfNotAttribute>() ||
         memberSymbol.HasAttribute<RIfFlagAttribute>() ||
         memberSymbol.HasAttribute<RIfNotFlagAttribute>() ||
         memberSymbol.HasAttribute<RIfNotEofAttribute>() ||
         memberSymbol.HasAttribute<RIfRemainingBytesAtLeastAttribute>())) {
      memberSymbol.Report(IF_NEEDS_NULLABLE_TYPE);
    }
  }
}

