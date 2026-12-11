using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary.parser;

internal static class StringMemberParser {
  public static IMemberType ParseString(
      IBetterSymbol memberBetterSymbol,
      IMemberType memberType,
      BoundMemberAttributes boundAttributes) {
    var stringLengthAttribute = boundAttributes.GetStringLength();
    var isNullTerminated =
        memberBetterSymbol.HasAttribute<NullTerminatedAttribute>();
    var terminatedByAttribute =
        memberBetterSymbol.GetAttribute<TerminatedByAttribute>();
    var encodingTypeAttribute =
        memberBetterSymbol.GetAttribute<StringEncodingAttribute>();

    var hasStringAttribute =
        stringLengthAttribute != null ||
        isNullTerminated ||
        terminatedByAttribute != null ||
        encodingTypeAttribute != null;
    if (!hasStringAttribute) {
      return memberType;
    }

    StringType? targetStringType = memberType switch {
        StringType s => s,
        SequenceMemberType {
            PointersToElements: not null,
            ElementType: StringType es,
        } => es,
        _ => null,
    };
    if (targetStringType == null) {
      return memberType;
    }

    var lengthSourceType =
        stringLengthAttribute?.Method ??
        (terminatedByAttribute != null
            ? StringLengthType.TERMINATED_BY
            : StringLengthType.NULL_TERMINATED);

    var updatedStringType = targetStringType with {
        EncodingType =
        encodingTypeAttribute?.EncodingType ?? StringEncodingType.ASCII,
        IsNullTerminated = isNullTerminated,
        LengthSourceType = lengthSourceType,
        ConstLength =
        lengthSourceType == StringLengthType.CONST
            ? stringLengthAttribute!.ConstLength
            : targetStringType.ConstLength,
        ImmediateLengthType =
        lengthSourceType == StringLengthType.IMMEDIATE_VALUE
            ? stringLengthAttribute!.ImmediateLengthType
            : targetStringType.ImmediateLengthType,
        LengthMember =
        lengthSourceType == StringLengthType.OTHER_MEMBER
            ? stringLengthAttribute!.OtherMember
            : targetStringType.LengthMember,
        Terminator =
        terminatedByAttribute?.EndToken ?? targetStringType.Terminator,
    };

    return memberType switch {
        StringType => updatedStringType,
        SequenceMemberType seqForStr => seqForStr with {
            ElementType = updatedStringType,
        },
        _ => memberType,
    };
  }
}
