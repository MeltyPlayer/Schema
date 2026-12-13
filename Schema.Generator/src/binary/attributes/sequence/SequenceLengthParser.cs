using System;

using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

internal class SequenceLengthParser : IAttributeParser {
  public IMemberType ParseIntoMemberType(IBetterSymbol memberBetterSymbol,
                                         ITypeInfo memberTypeInfo,
                                         IMemberType memberType,
                                         BoundMemberAttributes boundAttributes)
    => ParseIntoMemberType(memberBetterSymbol, null, memberTypeInfo, memberType, boundAttributes);

  public IMemberType ParseIntoMemberType(
      IBetterSymbol memberBetterSymbol,
      IBetterSymbol<INamedTypeSymbol>? containerBetterSymbol,
      ITypeInfo memberTypeInfo,
      IMemberType memberType,
      BoundMemberAttributes boundAttributes) {
    var lengthAttribute = boundAttributes.GetSequenceLength();
    var untilEndOfStreamAttribute =
        memberBetterSymbol.GetAttribute<RUntilEofAttribute>();

    if (memberType is SequenceMemberType {
            LengthSourceType: SequenceCountType.Unspecified
        } sequenceMemberType) {
      if (memberBetterSymbol.GetAttribute<ElementCountAttribute>() is {
              WidthMemberName: { } widthMemberName
          } && containerBetterSymbol != null) {
        if (AccessChainUtil.TryGetAccessChainForRelativeMember(
                memberBetterSymbol,
                containerBetterSymbol,
                widthMemberName,
                memberBetterSymbol.Name,
                assertOrder: true,
                assertAllUseSchema: false,
                out var widthChain,
                out _,
                out var widthTypeSymbol,
                out _) &&
            widthTypeSymbol.IsType<IntegerType>()) {
          return sequenceMemberType with {
              LengthSourceType = SequenceCountType.ImmediateValue,
              ImmediateLengthType = IntegerType.Undefined,
              LengthWidthChain = widthChain,
          };
        }

        return sequenceMemberType with {
            LengthSourceType = SequenceCountType.ImmediateValue,
            ImmediateLengthType = IntegerType.Undefined,
            HasInvalidLengthWidth = true,
        };
      }

      if (lengthAttribute != null) {
        return lengthAttribute.Method switch {
            SequenceCountType.ImmediateValue => sequenceMemberType with {
                LengthSourceType = SequenceCountType.ImmediateValue,
                ImmediateLengthType = lengthAttribute.LengthType,
                IsByteLength = lengthAttribute.IsByteLength,
            },
            SequenceCountType.OtherMember => sequenceMemberType with {
                LengthSourceType = SequenceCountType.OtherMember,
                LengthMember = lengthAttribute.OtherMember,
                IsByteLength = lengthAttribute.IsByteLength,
            },
            SequenceCountType.ConstLength => sequenceMemberType with {
                LengthSourceType = SequenceCountType.ConstLength,
                ConstLength = lengthAttribute.ConstLength,
                IsByteLength = lengthAttribute.IsByteLength,
            },
            _ => throw new NotImplementedException(),
        };
      }

      if (untilEndOfStreamAttribute != null) {
        return sequenceMemberType with {
            LengthSourceType = SequenceCountType.UntilEndOfStream,
        };
      }
    }

    return memberType;
  }
}

