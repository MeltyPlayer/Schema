using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class RequiredStringAttributeValidator
    : IValueMemberValidator {
  public static readonly Rule STRING_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE
      = new(
          $"Strings can only have one of {nameof(CharCountAttribute)}, {nameof(RCharCountAttribute)}, {nameof(NullTerminatedAttribute)}, or {nameof(TerminatedByAttribute)}",
          $"String member '{{0}}' can only have one of {nameof(CharCountAttribute)}, {nameof(RCharCountAttribute)}, {nameof(NullTerminatedAttribute)}, and {nameof(TerminatedByAttribute)}.");

  public static readonly Rule STRING_REQUIRES_ATTRIBUTE_RULE
      = new(
          $"Strings need a {nameof(CharCountAttribute)}, {nameof(RCharCountAttribute)}, {nameof(NullTerminatedAttribute)}, or {nameof(TerminatedByAttribute)}",
          $"String member '{{0}}' must have a {nameof(CharCountAttribute)}, {nameof(RCharCountAttribute)}, {nameof(NullTerminatedAttribute)}, or {nameof(TerminatedByAttribute)}.");

  public static readonly Rule READONLY_STRING_CANNOT_HAVE_EXACT_LENGTH_ATTRIBUTE_RULE
      = new(
          $"Readonly strings cannot have a {nameof(CharCountAttribute)} or {nameof(RCharCountAttribute)}",
          $"String member '{{0}}' is readonly, so it cannot have a {nameof(CharCountAttribute)} or {nameof(RCharCountAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (valueMember.MemberType is IConverterMemberType) {
      return;
    }

    var isDirectString = typeInfo?.Kind == SchemaTypeKind.STRING;
    var seqStringInfo = typeInfo as ISequenceTypeInfo;
    var isInlineStringSequence =
        seqStringInfo is { ElementTypeInfo.Kind: SchemaTypeKind.STRING };
    if (!isDirectString && !isInlineStringSequence) {
      return;
    }

    var exactLengthAttributeCount =
        (memberSymbol.HasAttribute<CharCountAttribute>() ? 1 : 0) +
        (memberSymbol.HasAttribute<RCharCountAttribute>() ? 1 : 0) +
        (memberSymbol.HasAttribute<StringByteCountAttribute>() ? 1 : 0) +
        (memberSymbol.HasAttribute<RStringByteCountAttribute>() ? 1 : 0);
    var lengthAttributeCount
        = exactLengthAttributeCount +
          (memberSymbol.HasAttribute<NullTerminatedAttribute>() ? 1 : 0) +
          (memberSymbol.HasAttribute<TerminatedByAttribute>() ? 1 : 0);

    if (isInlineStringSequence && !isDirectString) {
      if (lengthAttributeCount > 1) {
        memberSymbol.Report(STRING_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE);
      } else if (seqStringInfo!.IsLengthConst &&
                 seqStringInfo!.ElementTypeInfo.IsReadOnly &&
                 exactLengthAttributeCount >= 1) {
        memberSymbol.Report(READONLY_STRING_CANNOT_HAVE_EXACT_LENGTH_ATTRIBUTE_RULE);
      }
      return;
    }

    if (typeInfo!.IsReadOnly) {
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