using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class RUntilEofCannotBeUsedOnTypeWithSize0Validator
    : IValueMemberValidator {
  public static readonly Rule RUNTIL_EOF_CANNOT_BE_USED_WITH_EMPTY_ELEMENTS
      = new(
          $"{nameof(RUntilEofAttribute)} cannot be used with empty elements",
          $"Member '{{0}}' is an array whose element are size 0, so {nameof(RUntilEofAttribute)} would run in an infinite loop.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (memberSymbol.HasAttribute<RUntilEofAttribute>() &&
        valueMember.MemberType is ISequenceMemberType { ElementType: var elementType } &&
        SizeUtil.TryGetSizeOfType(elementType, out var size) &&
        size == 0) {
      memberSymbol.Report(RUNTIL_EOF_CANNOT_BE_USED_WITH_EMPTY_ELEMENTS);
    }
  }
}

