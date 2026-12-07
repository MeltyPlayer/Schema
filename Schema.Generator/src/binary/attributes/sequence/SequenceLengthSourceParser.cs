using System;

using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class SequenceLengthSourceParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType) {
    var lengthSourceAttribute =
        memberBetterSymbol
            .GetBoundAttribute<SequenceLengthSourceAttribute,
                ISequenceLengthSourceAttribute>() ??
        memberBetterSymbol
            .GetBoundAttribute<RSequenceLengthSourceAttribute,
                ISequenceLengthSourceAttribute>();
    var untilEndOfStreamAttribute =
        memberBetterSymbol.GetAttribute<RSequenceUntilEndOfStreamAttribute>();

    if (memberType is SequenceMemberType {
            LengthSourceType: SequenceLengthSourceType.UNSPECIFIED
        } sequenceMemberType) {
      if (lengthSourceAttribute != null) {
        return lengthSourceAttribute.Method switch {
            SequenceLengthSourceType.IMMEDIATE_VALUE => sequenceMemberType with {
                LengthSourceType = SequenceLengthSourceType.IMMEDIATE_VALUE,
                ImmediateLengthType = lengthSourceAttribute.LengthType,
            },
            SequenceLengthSourceType.OTHER_MEMBER => sequenceMemberType with {
                LengthSourceType = SequenceLengthSourceType.OTHER_MEMBER,
                LengthMember = lengthSourceAttribute.OtherMember,
            },
            SequenceLengthSourceType.CONST_LENGTH => sequenceMemberType with {
                LengthSourceType = SequenceLengthSourceType.CONST_LENGTH,
                ConstLength = lengthSourceAttribute.ConstLength,
            },
            _ => throw new NotImplementedException(),
        };
      }

      if (untilEndOfStreamAttribute != null) {
        return sequenceMemberType with {
            LengthSourceType = SequenceLengthSourceType.UNTIL_END_OF_STREAM,
        };
      }
    }

    return memberType;
  }
}