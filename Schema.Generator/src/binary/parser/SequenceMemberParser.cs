using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary.parser;

internal static class SequenceMemberParser {
  private static readonly SequenceLengthParser SEQUENCE_LENGTH_PARSER_ = new();

  public static IMemberType ParseSequence(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      ITypeInfo memberTypeInfo,
      IMemberType memberType,
      BoundMemberAttributes boundAttributes) {
    memberType = SEQUENCE_LENGTH_PARSER_.ParseIntoMemberType(
        memberBetterSymbol,
        memberTypeInfo,
        memberType,
        boundAttributes);

    if (memberType is not SequenceMemberType sequenceMemberType ||
        memberTypeInfo is not ISequenceTypeInfo seqTypeInfo) {
      return memberType;
    }

    var pointersToElementsAttr =
        (IPointersToElementsAttribute?) memberBetterSymbol
            .GetAttribute<PointersToElementsAttribute>() ??
        (IPointersToElementsAttribute?) memberBetterSymbol
            .GetAttribute<PointersToElementsOrNullAttribute>() ??
        (IPointersToElementsAttribute?) memberBetterSymbol
            .GetAttribute<RPointersToElementsAttribute>() ??
        memberBetterSymbol.GetAttribute<RPointersToElementsOrNullAttribute>();
    if (pointersToElementsAttr != null) {
      var isReadOnlyPtrs =
          memberBetterSymbol.HasAttribute<RPointersToElementsAttribute>() ||
          memberBetterSymbol.HasAttribute<RPointersToElementsOrNullAttribute>();

      IChain<IAccessChainNode>? baseChain = null;
      if (!string.IsNullOrWhiteSpace(pointersToElementsAttr.Base)) {
        AccessChainUtil.TryGetAccessChainForRelativeMember(
            memberBetterSymbol,
            containerBetterSymbol,
            pointersToElementsAttr.Base!,
            memberBetterSymbol.Name,
            assertOrder: true,
            assertAllUseSchema: !isReadOnlyPtrs &&
                                containerTypeSymbol.Implements<IBinarySerializable>(),
            out baseChain);
      }

      var baseQueue = string.IsNullOrWhiteSpace(pointersToElementsAttr.BaseQueue)
          ? null
          : pointersToElementsAttr.BaseQueue;

      sequenceMemberType = sequenceMemberType with {
          PointersToElements = new PointersToElementsModel(
              pointersToElementsAttr.PointerType,
              pointersToElementsAttr.NullValue,
              IsReadOnly: isReadOnlyPtrs,
              BaseChain: baseChain,
              BaseQueue: baseQueue,
              SelfRelative: pointersToElementsAttr.SelfRelative)
      };
    }

    var untilAttribute = memberBetterSymbol.GetAttribute<UntilAttribute>();
    if (untilAttribute != null) {
      var untilModel = UntilHelper.ParseUntilModel(
          untilAttribute,
          containerTypeSymbol,
          seqTypeInfo.ElementTypeInfo.TypeSymbol,
          sequenceMemberType.ElementType);
      sequenceMemberType = sequenceMemberType with {
          LengthSourceType =
          sequenceMemberType.LengthSourceType == SequenceLengthType.UNSPECIFIED
              ? SequenceLengthType.UNTIL_SENTINEL
              : sequenceMemberType.LengthSourceType,
          Until = untilModel,
      };
    }

    return sequenceMemberType;
  }
}
