using System;

using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class SequenceLengthParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType,
                                         BoundMemberAttributes boundAttributes) {
    var lengthAttribute = boundAttributes.GetSequenceLength();
    var untilEndOfStreamAttribute =
        memberBetterSymbol.GetAttribute<RUntilEofAttribute>();

    if (memberType is SequenceMemberType {
            LengthSourceType: SequenceLengthType.Unspecified
        } sequenceMemberType) {
      if (lengthAttribute != null) {
        return lengthAttribute.Method switch {
            SequenceLengthType.ImmediateValue => sequenceMemberType with {
                LengthSourceType = SequenceLengthType.ImmediateValue,
                ImmediateLengthType = lengthAttribute.LengthType,
                IsByteLength = lengthAttribute.IsByteLength,
            },
            SequenceLengthType.OtherMember => sequenceMemberType with {
                LengthSourceType = SequenceLengthType.OtherMember,
                LengthMember = lengthAttribute.OtherMember,
                IsByteLength = lengthAttribute.IsByteLength,
            },
            SequenceLengthType.ConstLength => sequenceMemberType with {
                LengthSourceType = SequenceLengthType.ConstLength,
                ConstLength = lengthAttribute.ConstLength,
                IsByteLength = lengthAttribute.IsByteLength,
            },
            _ => throw new NotImplementedException(),
        };
      }

      if (untilEndOfStreamAttribute != null) {
        return sequenceMemberType with {
            LengthSourceType = SequenceLengthType.UntilEndOfStream,
        };
      }
    }

    return memberType;
  }
}

