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
        containerBetterSymbol,
        memberTypeInfo,
        memberType,
        boundAttributes);

    if (memberType is not SequenceMemberType sequenceMemberType ||
        memberTypeInfo is not ISequenceTypeInfo seqTypeInfo) {
      return memberType;
    }

    if (UnionParser.TryParseSwitchOnElements(
            memberBetterSymbol,
            containerTypeSymbol,
            seqTypeInfo.ElementTypeInfo,
            sequenceMemberType.ElementType.IsNullable,
            out var switchOnElementsModel)) {
      sequenceMemberType = sequenceMemberType with {
          SwitchOnElements = switchOnElementsModel,
      };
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
              BytesPerUnit: pointersToElementsAttr.BytesPerUnit,
              FromEnd: pointersToElementsAttr.FromEnd,
              OffsetBias: pointersToElementsAttr.OffsetBias,
              SubtractBase: pointersToElementsAttr.SubtractBase,
              AddressMask: pointersToElementsAttr.AddressMask)
      };
    }

    var scopedToNextOffsetAttr =
        memberBetterSymbol.GetAttribute<RScopedToNextOffsetAttribute>();
    if (scopedToNextOffsetAttr != null &&
        SymbolTypeUtil.TryGetMemberRelativeToAnother(
            memberBetterSymbol,
            containerBetterSymbol,
            scopedToNextOffsetAttr.OffsetsMemberName,
            memberBetterSymbol.Name,
            true,
            out _,
            out _,
            out var offsetsTypeInfo) &&
        offsetsTypeInfo is ISequenceTypeInfo {
            ElementTypeInfo: IIntegerTypeInfo {
                IntegerType: not IntegerType.Undefined,
                IsNullable: false
            } offsetElemIntInfo
        }) {
      string? endOffsetMemberName = null;
      if (!string.IsNullOrWhiteSpace(scopedToNextOffsetAttr.EndOffset) &&
          SymbolTypeUtil.TryGetMemberRelativeToAnother(
              memberBetterSymbol,
              containerBetterSymbol,
              scopedToNextOffsetAttr.EndOffset!,
              memberBetterSymbol.Name,
              true,
              out _,
              out _,
              out _)) {
        endOffsetMemberName = scopedToNextOffsetAttr.EndOffset;
      }

      string? totalSizeMemberName = null;
      if (!string.IsNullOrWhiteSpace(scopedToNextOffsetAttr.TotalSize) &&
          SymbolTypeUtil.TryGetMemberRelativeToAnother(
              memberBetterSymbol,
              containerBetterSymbol,
              scopedToNextOffsetAttr.TotalSize!,
              memberBetterSymbol.Name,
              true,
              out _,
              out _,
              out _)) {
        totalSizeMemberName = scopedToNextOffsetAttr.TotalSize;
      }

      sequenceMemberType = sequenceMemberType with {
          ScopedToNextOffset = new ScopedToNextOffsetModel(
              scopedToNextOffsetAttr.OffsetsMemberName,
              offsetElemIntInfo.IntegerType,
              endOffsetMemberName,
              totalSizeMemberName,
              scopedToNextOffsetAttr.IncludedHeaderBytes,
              scopedToNextOffsetAttr.BytesPerUnit),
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
          sequenceMemberType.LengthSourceType == SequenceCountType.Unspecified
              ? SequenceCountType.UntilSentinel
              : sequenceMemberType.LengthSourceType,
          Until = untilModel,
      };
    } else if (untilSentinelAttribute != null) {
      var sentinelTargetType = sequenceMemberType.PointersToElements is { } ptrsModel
          ? new IntegerMemberType(
              PrimitiveType: ptrsModel.PointerType.AsPrimitiveType(),
              IsReadOnly: false,
              IsNullable: false,
              UseAltFormat: false,
              AltFormat: default,
              EnumQualifiedName: "",
              SizeOfStream: false,
              LengthOfStringMembers: default,
              LengthOfSequenceMembers: default,
              AccessChainToSizeOf: null,
              PointerToAttribute: null)
          : sequenceMemberType.ElementType;
      var untilModel = UntilHelper.ParseUntilSentinelModel(
          untilSentinelAttribute,
          sentinelTargetType);
      sequenceMemberType = sequenceMemberType with {
          LengthSourceType =
          sequenceMemberType.LengthSourceType == SequenceCountType.Unspecified
              ? SequenceCountType.UntilSentinel
              : sequenceMemberType.LengthSourceType,
          Until = untilModel,
      };
    }

    if (sequenceMemberType.ElementType is SequenceMemberType innerSeq &&
        seqTypeInfo.ElementTypeInfo is ISequenceTypeInfo innerSeqTypeInfo) {
      innerSeq = ParseInnerSequence_(
          containerBetterSymbol,
          containerTypeSymbol,
          memberBetterSymbol,
          innerSeqTypeInfo,
          innerSeq);
      sequenceMemberType = sequenceMemberType with { ElementType = innerSeq };
    }

    var elementAlignStart = boundAttributes.GetElementAlignStart();
    var elementAlignEnd = boundAttributes.GetElementAlignEnd();
    if (elementAlignStart != null || elementAlignEnd != null) {
      sequenceMemberType = sequenceMemberType with {
          ElementAlignStart = elementAlignStart,
          ElementAlignEnd = elementAlignEnd,
      };
    }

    return sequenceMemberType;
  }

  private static SequenceMemberType ParseInnerSequence_(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      ISequenceTypeInfo innerSeqTypeInfo,
      SequenceMemberType innerSeq) {
    var innerCountAttr = memberBetterSymbol.GetAttribute<InnerElementCountAttribute>();
    var innerRElemCountAttr = memberBetterSymbol.GetAttribute<InnerRElementCountAttribute>();
    var innerUntilEofAttr = memberBetterSymbol.GetAttribute<InnerRUntilEofAttribute>();
    var innerUntilSentinelAttr = memberBetterSymbol.GetAttribute<InnerUntilSentinelAttribute>();

    if (innerCountAttr != null) {
      innerSeq = innerCountAttr.Method switch {
          SequenceCountType.ImmediateValue => innerSeq with {
              LengthSourceType = SequenceCountType.ImmediateValue,
              ImmediateLengthType = innerCountAttr.LengthType,
          },
          SequenceCountType.ConstLength => innerSeq with {
              LengthSourceType = SequenceCountType.ConstLength,
              ConstLength = innerCountAttr.ConstLength,
          },
          SequenceCountType.OtherMember => ParseInnerOtherMember_(
              memberBetterSymbol,
              containerBetterSymbol,
              innerCountAttr.OtherMemberName!,
              innerSeq),
          _ => innerSeq,
      };
    } else if (innerRElemCountAttr != null) {
      innerSeq = ParseInnerOtherMember_(
          memberBetterSymbol,
          containerBetterSymbol,
          innerRElemCountAttr.OtherMemberName,
          innerSeq);
    } else if (innerUntilEofAttr != null) {
      innerSeq = innerSeq with {
          LengthSourceType = SequenceCountType.UntilEndOfStream,
      };
    } else if (innerUntilSentinelAttr != null) {
      var dummyUntilAttr = new UntilSentinelAttribute(innerUntilSentinelAttr.SentinelValue) {
          IncludeTerminator = innerUntilSentinelAttr.IncludeTerminator,
      };
      var untilModel = UntilHelper.ParseUntilSentinelModel(
          dummyUntilAttr,
          innerSeq.ElementType);
      innerSeq = innerSeq with {
          LengthSourceType = SequenceCountType.UntilSentinel,
          Until = untilModel,
      };
    }

    return innerSeq;
  }

  private static SequenceMemberType ParseInnerOtherMember_(
      IBetterSymbol memberBetterSymbol,
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      string otherMemberName,
      SequenceMemberType innerSeq) {
    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            memberBetterSymbol,
            containerBetterSymbol,
            otherMemberName,
            memberBetterSymbol.Name,
            assertOrder: true,
            assertAllUseSchema: false,
            out var chain,
            out var otherBetterSym,
            out var otherTypeSymbol,
            out var otherTypeInfo)) {
      return innerSeq;
    }

    if (otherTypeSymbol.IsType<IntegerType>()) {
      return innerSeq with {
          LengthSourceType = SequenceCountType.ImmediateValue,
          ImmediateLengthType = IntegerType.Undefined,
          LengthWidthChain = chain,
      };
    }

    if (otherTypeInfo is IIntegerTypeInfo) {
      var resolver = new MemberReferenceResolver(
          memberBetterSymbol,
          containerBetterSymbol,
          memberBetterSymbol.Name);
      if (resolver.TryGetReadTimeOnlySourceRelativeToContainer(
              otherMemberName,
              out var memberRef)) {
        return innerSeq with {
            LengthSourceType = SequenceCountType.OtherMember,
            LengthMember = memberRef,
        };
      }
    }

    return innerSeq;
  }
}
