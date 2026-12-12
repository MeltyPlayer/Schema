using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class ScopedSizeValidator : IValueMemberValidator {
  public static readonly Rule
      CANNOT_HAVE_BOTH_SCOPED_SIZE_ATTRIBUTES_RULE
          = new(
              $"Member cannot have both {nameof(ScopedSizeAttribute)} and {nameof(RScopedSizeAttribute)}",
              $"Member '{{0}}' cannot have both {nameof(ScopedSizeAttribute)} and {nameof(RScopedSizeAttribute)}.");

  public static readonly Rule
      SCOPED_SIZE_MUST_POINT_TO_INTEGER_RULE
          = new(
              $"{nameof(RScopedSizeAttribute)} must point to an integer",
              $"Member '{{0}}' has {nameof(RScopedSizeAttribute)} pointing to a non-integer member.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var hasReadWrite = memberSymbol.HasAttribute<ScopedSizeAttribute>();
    var hasReadOnly = memberSymbol.HasAttribute<RScopedSizeAttribute>();
    if (hasReadWrite && hasReadOnly) {
      memberSymbol.Report(CANNOT_HAVE_BOTH_SCOPED_SIZE_ATTRIBUTES_RULE);
      return;
    }

    if (valueMember.ScopedSize is {
            Method: ScopedSizeType.OtherMember,
            OtherMember: var other
        } &&
        (!other.IsInteger ||
         other.IsNullable ||
         other.PrimitiveType is SchemaPrimitiveType.Int128
                             or SchemaPrimitiveType.UInt128)) {
      memberSymbol.Report(SCOPED_SIZE_MUST_POINT_TO_INTEGER_RULE);
    }
  }
}

