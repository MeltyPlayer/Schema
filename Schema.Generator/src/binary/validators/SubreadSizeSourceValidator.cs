using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class SubreadSizeSourceValidator : IValueMemberValidator {
  public static readonly Rule
      CANNOT_HAVE_BOTH_SUBREAD_SIZE_ATTRIBUTES_RULE
          = new(
              $"Member cannot have both {nameof(SubreadSizeSourceAttribute)} and {nameof(RSubreadSizeSourceAttribute)}",
              $"Member '{{0}}' cannot have both {nameof(SubreadSizeSourceAttribute)} and {nameof(RSubreadSizeSourceAttribute)}.");

  public static readonly Rule
      SUBREAD_SIZE_SOURCE_MUST_POINT_TO_INTEGER_RULE
          = new(
              $"{nameof(RSubreadSizeSourceAttribute)} must point to an integer",
              $"Member '{{0}}' has {nameof(RSubreadSizeSourceAttribute)} pointing to a non-integer member.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember) {
    var hasReadWrite = memberSymbol.HasAttribute<SubreadSizeSourceAttribute>();
    var hasReadOnly = memberSymbol.HasAttribute<RSubreadSizeSourceAttribute>();
    if (hasReadWrite && hasReadOnly) {
      memberSymbol.Report(CANNOT_HAVE_BOTH_SUBREAD_SIZE_ATTRIBUTES_RULE);
      return;
    }

    if (valueMember.SubreadSize is {
            Method: SubreadSizeSourceType.OTHER_MEMBER,
            OtherMember: { IsInteger: false }
        }) {
      memberSymbol.Report(SUBREAD_SIZE_SOURCE_MUST_POINT_TO_INTEGER_RULE);
    }
  }
}

