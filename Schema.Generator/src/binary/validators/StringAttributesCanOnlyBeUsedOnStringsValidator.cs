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
          $"{nameof(CharCountAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(CharCountAttribute)}.");

  public static readonly Rule RSTRING_LENGTH_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(RCharCountAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(RCharCountAttribute)}.");

  public static readonly Rule NULL_TERMINATED_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(NullTerminatedAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(NullTerminatedAttribute)}.");

  public static readonly Rule TERMINATED_BY_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(TerminatedByAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(TerminatedByAttribute)}.");

  public static readonly Rule STRING_BYTE_COUNT_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(StringByteCountAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(StringByteCountAttribute)}.");

  public static readonly Rule RSTRING_BYTE_COUNT_CAN_ONLY_BE_USED_ON_STRINGS_RULE
      = new(
          $"{nameof(RStringByteCountAttribute)} can only be used on strings",
          $"Member '{{0}}' is not a string, so it cannot have a {nameof(RStringByteCountAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (typeInfo?.Kind == SchemaTypeKind.STRING ||
        typeInfo is ISequenceTypeInfo {
            ElementTypeInfo.Kind: SchemaTypeKind.STRING
        } ||
        typeInfo is ISequenceTypeInfo {
            ElementTypeInfo: ISequenceTypeInfo {
                ElementTypeInfo.Kind: SchemaTypeKind.STRING
            }
        } ||
        valueMember.MemberType is IUnionMemberType ||
        (valueMember.MemberType as ISequenceMemberType)?.SwitchOnElements != null) {
      return;
    }

    if (memberSymbol.HasAttribute<StringEncodingAttribute>()) {
      memberSymbol.Report(STRING_ENCODING_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<CharCountAttribute>()) {
      memberSymbol.Report(STRING_LENGTH_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<RCharCountAttribute>()) {
      memberSymbol.Report(RSTRING_LENGTH_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<NullTerminatedAttribute>()) {
      memberSymbol.Report(NULL_TERMINATED_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<TerminatedByAttribute>()) {
      memberSymbol.Report(TERMINATED_BY_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<StringByteCountAttribute>()) {
      memberSymbol.Report(STRING_BYTE_COUNT_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
    if (memberSymbol.HasAttribute<RStringByteCountAttribute>()) {
      memberSymbol.Report(RSTRING_BYTE_COUNT_CAN_ONLY_BE_USED_ON_STRINGS_RULE);
    }
  }
}