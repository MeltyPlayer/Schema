using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class RequiredStringAttributeValidator
    : IValueMemberValidator {
  public static readonly Rule STRING_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE
      = new(
          $"Strings can only have one of {nameof(StringLengthAttribute)}, {nameof(RStringLengthAttribute)}, {nameof(NullTerminatedAttribute)}, or {nameof(TerminatedByAttribute)}",
          $"String member '{{0}}' can only have one of {nameof(StringLengthAttribute)}, {nameof(RStringLengthAttribute)}, {nameof(NullTerminatedAttribute)}, and {nameof(TerminatedByAttribute)}.");

  public static readonly Rule STRING_REQUIRES_ATTRIBUTE_RULE
      = new(
          $"Strings need a {nameof(StringLengthAttribute)}, {nameof(RStringLengthAttribute)}, {nameof(NullTerminatedAttribute)}, or {nameof(TerminatedByAttribute)}",
          $"String member '{{0}}' must have a {nameof(StringLengthAttribute)}, {nameof(RStringLengthAttribute)}, {nameof(NullTerminatedAttribute)}, or {nameof(TerminatedByAttribute)}.");

  public static readonly Rule READONLY_STRING_CANNOT_HAVE_EXACT_LENGTH_ATTRIBUTE_RULE
      = new(
          $"Readonly strings cannot have a {nameof(StringLengthAttribute)} or {nameof(RStringLengthAttribute)}",
          $"String member '{{0}}' is readonly, so it cannot have a {nameof(StringLengthAttribute)} or {nameof(RStringLengthAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (typeInfo?.Kind != SchemaTypeKind.STRING) {
      return;
    }

    var exactLengthAttributeCount =
        (memberSymbol.HasAttribute<StringLengthAttribute>() ? 1 : 0) +
        (memberSymbol.HasAttribute<RStringLengthAttribute>() ? 1 : 0);
    var lengthAttributeCount
        = exactLengthAttributeCount +
          (memberSymbol.HasAttribute<NullTerminatedAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<TerminatedByAttribute>() ? 1 : 0);
    if (typeInfo.IsReadOnly) {
      if (exactLengthAttributeCount >= 1) {
        memberSymbol.Report(READONLY_STRING_CANNOT_HAVE_EXACT_LENGTH_ATTRIBUTE_RULE);
      }
    } else {
      if (lengthAttributeCount > 1) {
        memberSymbol.Report(STRING_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE);
      } else if (lengthAttributeCount == 0) {
        memberSymbol.Report(STRING_REQUIRES_ATTRIBUTE_RULE);
      }
    }
  }
}