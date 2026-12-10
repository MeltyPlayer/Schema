using System;

using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class SequenceLengthParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType) {
    var lengthAttribute =
        memberBetterSymbol
            .GetBoundAttribute<SequenceLengthAttribute,
                ISequenceLengthAttribute>() ??
        memberBetterSymbol
            .GetBoundAttribute<RSequenceLengthAttribute,
                ISequenceLengthAttribute>();
    var untilEndOfStreamAttribute =
        memberBetterSymbol.GetAttribute<RUntilEofAttribute>();

    if (memberType is SequenceMemberType {
            LengthSourceType: SequenceLengthType.UNSPECIFIED
        } sequenceMemberType) {
      if (lengthAttribute != null) {
        return lengthAttribute.Method switch {
            SequenceLengthType.IMMEDIATE_VALUE => sequenceMemberType with {
                LengthSourceType = SequenceLengthType.IMMEDIATE_VALUE,
                ImmediateLengthType = lengthAttribute.LengthType,
            },
            SequenceLengthType.OTHER_MEMBER => sequenceMemberType with {
                LengthSourceType = SequenceLengthType.OTHER_MEMBER,
                LengthMember = lengthAttribute.OtherMember,
            },
            SequenceLengthType.CONST_LENGTH => sequenceMemberType with {
                LengthSourceType = SequenceLengthType.CONST_LENGTH,
                ConstLength = lengthAttribute.ConstLength,
            },
            _ => throw new NotImplementedException(),
        };
      }

      if (untilEndOfStreamAttribute != null) {
        return sequenceMemberType with {
            LengthSourceType = SequenceLengthType.UNTIL_END_OF_STREAM,
        };
      }
    }

    return memberType;
  }
}

