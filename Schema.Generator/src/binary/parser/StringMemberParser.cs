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
        SequenceMemberType { ElementType: StringType es } => es,
        _ => null,
    };
    if (targetStringType == null) {
      return memberType;
    }

    var lengthSourceType =
        stringLengthAttribute?.Method ??
        (terminatedByAttribute != null
            ? StringCountType.TerminatedBy
            : isNullTerminated
                ? StringCountType.NullTerminated
                : targetStringType.IsReadOnly
                    ? StringCountType.Unspecified
                    : StringCountType.NullTerminated);

    var updatedStringType = targetStringType with {
        EncodingType =
        encodingTypeAttribute?.EncodingType ?? TextEncoding.Ascii,
        IsNullTerminated = isNullTerminated,
        LengthSourceType = lengthSourceType,
        ConstLength =
        lengthSourceType == StringCountType.Const
            ? stringLengthAttribute!.ConstLength
            : targetStringType.ConstLength,
        ImmediateLengthType =
        lengthSourceType == StringCountType.ImmediateValue
            ? stringLengthAttribute!.ImmediateLengthType
            : targetStringType.ImmediateLengthType,
        LengthMember =
        lengthSourceType == StringCountType.OtherMember
            ? stringLengthAttribute!.OtherMember
            : targetStringType.LengthMember,
        Terminator =
        terminatedByAttribute?.EndToken ?? targetStringType.Terminator,
        IsByteLength = stringLengthAttribute?.IsByteLength ?? false,
        PadChar = stringLengthAttribute?.PadChar ?? '\0',
        TrimPadding = stringLengthAttribute?.TrimPadding ?? true,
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
