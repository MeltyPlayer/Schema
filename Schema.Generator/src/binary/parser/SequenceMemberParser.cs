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
              SelfRelative: pointersToElementsAttr.SelfRelative,
              BytesPerUnit: pointersToElementsAttr.BytesPerUnit)
      };
    }

    var untilPredicateAttribute =
        memberBetterSymbol.GetAttribute<UntilPredicateAttribute>();
    var untilSentinelAttribute =
        memberBetterSymbol.GetAttribute<UntilSentinelAttribute>();
    if (untilPredicateAttribute != null) {
      var untilModel = UntilHelper.ParseUntilPredicateModel(
          untilPredicateAttribute,
          containerTypeSymbol,
          seqTypeInfo.ElementTypeInfo.TypeSymbol);
      sequenceMemberType = sequenceMemberType with {
          LengthSourceType =
          sequenceMemberType.LengthSourceType == SequenceLengthType.Unspecified
              ? SequenceLengthType.UntilSentinel
              : sequenceMemberType.LengthSourceType,
          Until = untilModel,
      };
    } else if (untilSentinelAttribute != null) {
      var untilModel = UntilHelper.ParseUntilSentinelModel(
          untilSentinelAttribute,
          sequenceMemberType.ElementType);
      sequenceMemberType = sequenceMemberType with {
          LengthSourceType =
          sequenceMemberType.LengthSourceType == SequenceLengthType.Unspecified
              ? SequenceLengthType.UntilSentinel
              : sequenceMemberType.LengthSourceType,
          Until = untilModel,
      };
    }

    return sequenceMemberType;
  }
}
