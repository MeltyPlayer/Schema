using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class StringAttributesCanOnlyBeUsedOnStringsValidator : IValueMemberValidator {
  public static readonly Rule STRING_ENCODING_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(StringEncodingAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(StringEncodingAttribute)}.");
  
  public static readonly Rule STRING_LENGTH_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(StringLengthAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(StringLengthAttribute)}.");

  public static readonly Rule RSTRING_LENGTH_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(RStringLengthAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(RStringLengthAttribute)}.");

  public static readonly Rule NULL_TERMINATED_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(NullTerminatedAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(NullTerminatedAttribute)}.");

  public static readonly Rule TERMINATED_BY_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(TerminatedByAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(TerminatedByAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (typeInfo?.Kind == SchemaTypeKind.STRING ||
        (typeInfo is ISequenceTypeInfo {
             ElementTypeInfo.Kind: SchemaTypeKind.STRING
         } &&
         (memberSymbol.HasAttribute<PointersToElementsAttribute>() ||
          memberSymbol.HasAttribute<PointersToElementsOrNullAttribute>() ||
          memberSymbol.HasAttribute<RPointersToElementsAttribute>() ||
          memberSymbol.HasAttribute<RPointersToElementsOrNullAttribute>()))) {
      return;
    }

    if (memberSymbol.HasAttribute<StringEncodingAttribute>()) {
      memberSymbol.Report(STRING_ENCODING_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<StringLengthAttribute>()) {
      memberSymbol.Report(STRING_LENGTH_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<RStringLengthAttribute>()) {
      memberSymbol.Report(RSTRING_LENGTH_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<NullTerminatedAttribute>()) {
      memberSymbol.Report(NULL_TERMINATED_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<TerminatedByAttribute>()) {
      memberSymbol.Report(TERMINATED_BY_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
  }
}