using System;

using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class SequenceLengthSourceParser : IAttributeParser {
  public void ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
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

    if (memberType is BinarySchemaContainerParser.SequenceMemberType
        sequenceMemberType) {
      if (sequenceMemberType.LengthSourceType ==
          SequenceLengthSourceType.UNSPECIFIED) {
        if (lengthSourceAttribute != null) {
          sequenceMemberType.LengthSourceType =
              lengthSourceAttribute.Method;

          switch (sequenceMemberType.LengthSourceType) {
            case SequenceLengthSourceType.IMMEDIATE_VALUE: {
              sequenceMemberType.ImmediateLengthType =
                  lengthSourceAttribute.LengthType;
              break;
            }
            case SequenceLengthSourceType.OTHER_MEMBER: {
              sequenceMemberType.LengthMember =
                  MemberReferenceUtil.WrapMemberReference(
                      lengthSourceAttribute.OtherMember!);
              break;
            }
            case SequenceLengthSourceType.CONST_LENGTH: {
              sequenceMemberType.ConstLength =
                  lengthSourceAttribute.ConstLength;
              break;
            }
            default:
              throw new NotImplementedException();
          }
        } else if (untilEndOfStreamAttribute != null) {
          sequenceMemberType.LengthSourceType =
              SequenceLengthSourceType.UNTIL_END_OF_STREAM;
        }
      }
    }
  }
}