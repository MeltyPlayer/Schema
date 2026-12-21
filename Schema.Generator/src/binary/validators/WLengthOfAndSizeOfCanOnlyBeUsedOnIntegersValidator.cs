using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator : IValueMemberValidator {
  public static readonly Rule
      WLENGTH_OF_SEQUENCE_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WElementCountOfAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WElementCountOfAttribute)}.");
  
  public static readonly Rule
      WLENGTH_OF_STRING_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WCharCountOfAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WCharCountOfAttribute)}.");

  public static readonly Rule
      WSIZE_OF_MEMBER_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WSizeOfMemberAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WSizeOfMemberAttribute)}.");
  
  public static readonly Rule
      WSIZE_OF_STREAM_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WSizeOfStreamAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WSizeOfStreamAttribute)}.");

  public static readonly Rule
      WSIZE_OF_BASE_POSITION_SCOPE_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WSizeOfBasePositionScopeAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WSizeOfBasePositionScopeAttribute)}.");

  public static readonly Rule
      MISSING_BASE_POSITION_SCOPE_FOR_WSIZE_RULE
          = new(
              $"{nameof(WSizeOfBasePositionScopeAttribute)} requires an enclosing [BasePositionScope]",
              $"Container '{{0}}' reaches [{nameof(WSizeOfBasePositionScopeAttribute)}] member '{{1}}' in '{{2}}' without an enclosing [{nameof(BasePositionScopeAttribute)}].");

  public static readonly Rule
      WBYTE_LENGTH_OF_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WSequenceByteCountOfAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WSequenceByteCountOfAttribute)}.");

  public static readonly Rule
      WSTRING_BYTE_COUNT_OF_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WStringByteCountOfAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WStringByteCountOfAttribute)}.");

  public static readonly Rule
      WCHECKSUM_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
          = new(
              $"{nameof(WChecksumAttribute)} can only be used on integers",
              $"Member '{{0}}' is not an integer, so it cannot be used with {nameof(WChecksumAttribute)}.");

  public static readonly Rule
      CONFLICTING_WRITE_ATTRIBUTES_RULE
          = new(
              "Member cannot combine incompatible computed write attributes",
              "Member '{0}' cannot combine incompatible computed write attributes ([WPointerTo*], [WSizeOfMember], [WSizeOfStream], [WSizeOfBasePositionScope], [WElementCountOf]/[WCharCountOf]/[WSequenceByteCountOf]/[WStringByteCountOf], [WHasValue], [WChecksum]).");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var hasPointerTo =
        memberSymbol.HasAttribute<WPointerToAttribute>() ||
        memberSymbol.HasAttribute<WPointerToOrNullAttribute>();
    var hasSizeOfMember = memberSymbol.HasAttribute<WSizeOfMemberAttribute>();
    var hasSizeOfStream = memberSymbol.HasAttribute<WSizeOfStreamAttribute>();
    var hasSizeOfBasePositionScope =
        memberSymbol.HasAttribute<WSizeOfBasePositionScopeAttribute>();
    var hasLengthOf =
        memberSymbol.HasAttribute<WElementCountOfAttribute>() ||
        memberSymbol.HasAttribute<WCharCountOfAttribute>() ||
        memberSymbol.HasAttribute<WSequenceByteCountOfAttribute>() ||
        memberSymbol.HasAttribute<WStringByteCountOfAttribute>();
    var hasHasValue =
        memberSymbol.HasAttribute<WHasValueAttribute>() ||
        memberSymbol.HasAttribute<WIsNullAttribute>();
    var hasHasValueFlag =
        memberSymbol.HasAttribute<WHasValueFlagAttribute>() ||
        memberSymbol.HasAttribute<WIsNullFlagAttribute>();
    var hasChecksum = memberSymbol.HasAttribute<WChecksumAttribute>();
    var writeKindCount =
        (hasPointerTo ? 1 : 0) +
        (hasSizeOfMember ? 1 : 0) +
        (hasSizeOfStream ? 1 : 0) +
        (hasSizeOfBasePositionScope ? 1 : 0) +
        (hasLengthOf ? 1 : 0) +
        (hasHasValue ? 1 : 0) +
        (hasHasValueFlag ? 1 : 0) +
        (hasChecksum ? 1 : 0);
    if (writeKindCount > 1) {
      memberSymbol.Report(CONFLICTING_WRITE_ATTRIBUTES_RULE);
    }

    if (typeInfo is IIntegerTypeInfo {
            IntegerType: not IntegerType.Undefined,
            IsNullable: false
        }) {
      return;
    }

    var isSupportedIntSequence =
        typeInfo is ISequenceTypeInfo {
            ArrayRank: 1,
            IsNullable: false,
            SequenceType: SequenceType.MUTABLE_ARRAY
                       or SequenceType.IMMUTABLE_ARRAY
                       or SequenceType.MUTABLE_LIST
                       or SequenceType.READ_ONLY_LIST
                       or SequenceType.MEMORY
                       or SequenceType.READ_ONLY_MEMORY,
            ElementTypeInfo: IIntegerTypeInfo {
                IntegerType: not IntegerType.Undefined,
                IsNullable: false
            }
        };

    if (hasChecksum) {
      memberSymbol.Report(WCHECKSUM_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }

    if (!isSupportedIntSequence) {
      if (memberSymbol.HasAttribute<WElementCountOfAttribute>()) {
        memberSymbol.Report(WLENGTH_OF_SEQUENCE_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
      }
      if (memberSymbol.HasAttribute<WCharCountOfAttribute>()) {
        memberSymbol.Report(WLENGTH_OF_STRING_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
      }
      if (memberSymbol.HasAttribute<WSequenceByteCountOfAttribute>()) {
        memberSymbol.Report(WBYTE_LENGTH_OF_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
      }
      if (memberSymbol.HasAttribute<WStringByteCountOfAttribute>()) {
        memberSymbol.Report(WSTRING_BYTE_COUNT_OF_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
      }
    }
    if (memberSymbol.HasAttribute<WSizeOfMemberAttribute>()) {
      memberSymbol.Report(WSIZE_OF_MEMBER_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }
    if (memberSymbol.HasAttribute<WSizeOfStreamAttribute>()) {
      memberSymbol.Report(WSIZE_OF_STREAM_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }
    if (memberSymbol.HasAttribute<WSizeOfBasePositionScopeAttribute>()) {
      memberSymbol.Report(WSIZE_OF_BASE_POSITION_SCOPE_CAN_ONLY_BE_USED_ON_INTEGERS_RULE);
    }
  }
}