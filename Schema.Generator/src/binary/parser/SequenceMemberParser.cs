using System.Collections.Generic;
using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.generators;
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
      BoundMemberAttributes boundAttributes,
      IOffset? memberOffset = null,
      bool usesReadNewConstruction = false) {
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

      var ptrsAttrData = System.Linq.Enumerable.FirstOrDefault(
          memberBetterSymbol.Symbol.GetAttributes(),
          a => a.AttributeClass is { } cls &&
               (cls.IsAttribute<PointersToElementsAttribute>() ||
                cls.IsAttribute<PointersToElementsOrNullAttribute>() ||
                cls.IsAttribute<RPointersToElementsAttribute>() ||
                cls.IsAttribute<RPointersToElementsOrNullAttribute>()));

      PointerAttributeParseHelper.ParseBaseModifiers(
          containerBetterSymbol,
          memberBetterSymbol,
          ptrsAttrData,
          pointersToElementsAttr.Base,
          assertOrder: true,
          assertAllUseSchema: !isReadOnlyPtrs &&
                              containerTypeSymbol.Implements<IBinarySerializable>(),
          out var baseChain,
          out var baseDeferred,
          out var baseLabel);

      PointerAttributeParseHelper.ParseOriginModifiers(
          containerBetterSymbol,
          memberBetterSymbol,
          pointersToElementsAttr.PointerOrigin,
          pointersToElementsAttr.PointerOriginMember,
          assertOrder: true,
          usesReadNewConstruction: isReadOnlyPtrs && usesReadNewConstruction,
          out var originMemberChain,
          out var hasConflictingOrigin,
          out var hasInvalidOriginMember,
          out var isReadNewParentOriginError);

      PointerResolverParser.TryParse(
          containerBetterSymbol,
          memberBetterSymbol,
          pointersToElementsAttr.Resolver,
          pointersToElementsAttr.PointerType,
          out var resolverChain,
          out var resolverAddressTypeName);

      var nullIfZeroResolved =
          (pointersToElementsAttr as RPointersToElementsOrNullAttribute)?.NullIfZeroResolved ??
          (pointersToElementsAttr as PointersToElementsOrNullAttribute)?.NullIfZeroResolved ??
          false;

      sequenceMemberType = sequenceMemberType with {
          PointersToElements = new PointersToElementsModel(
              pointersToElementsAttr.PointerType,
              pointersToElementsAttr.NullValue,
              IsReadOnly: isReadOnlyPtrs,
              BaseChain: baseChain,
              BaseDeferred: baseDeferred,
              BaseLabel: baseLabel,
              SelfRelative: pointersToElementsAttr.SelfRelative,
              BytesPerUnit: pointersToElementsAttr.BytesPerUnit,
              FromEnd: pointersToElementsAttr.FromEnd,
              OffsetBias: pointersToElementsAttr.OffsetBias,
              PointerOrigin: pointersToElementsAttr.PointerOrigin,
              AddressMask: pointersToElementsAttr.AddressMask,
              ResolverChain: resolverChain,
              ResolverAddressTypeQualifiedName: resolverAddressTypeName,
              PointerOriginMemberChain: originMemberChain,
              NullIfZeroResolved: nullIfZeroResolved,
              HasConflictingOrigin: hasConflictingOrigin,
              HasInvalidOriginMember: hasInvalidOriginMember,
              IsReadNewParentOriginError: isReadNewParentOriginError)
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
        } offsetsSeqInfo) {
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

      var siblingOffsetRefs = new List<SiblingOffsetRef>();
      if (scopedToNextOffsetAttr.SiblingOffsets is { Length: > 0 } rawSiblings) {
        foreach (var siblingName in rawSiblings) {
          if (string.IsNullOrWhiteSpace(siblingName)) {
            continue;
          }

          if (SymbolTypeUtil.TryGetMemberRelativeToAnother(
                  memberBetterSymbol,
                  containerBetterSymbol,
                  siblingName,
                  memberBetterSymbol.Name,
                  assertOrder: true,
                  out _,
                  out _,
                  out var siblingTypeInfo)) {
            if (siblingTypeInfo is IIntegerTypeInfo {
                    IntegerType: not IntegerType.Undefined,
                    IsNullable: false
                }) {
              siblingOffsetRefs.Add(new SiblingOffsetRef(siblingName, IsSequence: false, default, IsValid: true));
            } else if (siblingTypeInfo is ISequenceTypeInfo {
                           SequenceType: SequenceType.MUTABLE_ARRAY
                                      or SequenceType.IMMUTABLE_ARRAY
                                      or SequenceType.MUTABLE_LIST
                                      or SequenceType.READ_ONLY_LIST
                                      or SequenceType.MEMORY
                                      or SequenceType.READ_ONLY_MEMORY,
                           ArrayRank: 1,
                           IsNullable: false,
                           ElementTypeInfo: IIntegerTypeInfo {
                               IntegerType: not IntegerType.Undefined,
                               IsNullable: false
                           }
                       } siblingSeqInfo) {
              siblingOffsetRefs.Add(new SiblingOffsetRef(siblingName, IsSequence: true, siblingSeqInfo.SequenceType, IsValid: true));
            } else {
              siblingOffsetRefs.Add(new SiblingOffsetRef(siblingName, false, default, IsValid: false));
            }
          } else {
            siblingOffsetRefs.Add(new SiblingOffsetRef(siblingName, false, default, IsValid: false));
          }
        }
      }

      sequenceMemberType = sequenceMemberType with {
          ScopedToNextOffset = new ScopedToNextOffsetModel(
              scopedToNextOffsetAttr.OffsetsMemberName,
              offsetElemIntInfo.IntegerType,
              endOffsetMemberName,
              totalSizeMemberName,
              scopedToNextOffsetAttr.IncludedHeaderBytes,
              scopedToNextOffsetAttr.BytesPerUnit,
              SkipZero: scopedToNextOffsetAttr.SkipZero,
              SiblingOffsets: siblingOffsetRefs.ToEquatableArray(),
              OffsetsSequenceKind: offsetsSeqInfo.SequenceType),
      };
    }

    if (NextOffsetHelper.TryParse(
            containerBetterSymbol,
            containerTypeSymbol,
            memberBetterSymbol,
            seqTypeInfo,
            out var nextOffsetModel)) {
      sequenceMemberType = sequenceMemberType with {
          NextOffset = nextOffsetModel,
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
      var hasInvalidFirstMemberContext =
          sequenceMemberType.SwitchOnElements != null ||
          sequenceMemberType.PointersToElements != null ||
          sequenceMemberType.NextOffset != null ||
          sequenceMemberType.ScopedToNextOffset != null ||
          (untilSentinelAttribute.FirstMemberOnly &&
           sequenceMemberType.LengthSourceType != SequenceCountType.Unspecified);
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
          sentinelTargetType,
          elementTypeSymbol: seqTypeInfo.ElementTypeInfo.TypeSymbol,
          parentContainerSymbol: containerTypeSymbol,
          symbolCache: containerBetterSymbol.SymbolCache,
          hasInvalidContext: hasInvalidFirstMemberContext);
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

    if (sequenceMemberType.LengthSourceType == SequenceCountType.Unspecified) {
      if (memberOffset is {
              OffsetMemberIsSequence: true,
              OffsetMemberName: { } offsetSeqName
          }) {
        var resolver = new MemberReferenceResolver(
            memberBetterSymbol,
            containerBetterSymbol,
            memberBetterSymbol.Name);
        if (resolver.TryGetReadTimeOnlySourceRelativeToContainer(
                offsetSeqName,
                out var offsetSeqRef)) {
          sequenceMemberType = sequenceMemberType with {
              LengthSourceType = SequenceCountType.OtherMember,
              LengthMember = offsetSeqRef,
          };
        }
      } else if (sequenceMemberType.ElementType is ISequenceMemberType {
                     LengthSourceType: SequenceCountType.OtherMember,
                     LengthMember: { IsSequence: true } innerSeqLenRef
                 }) {
        sequenceMemberType = sequenceMemberType with {
            LengthSourceType = SequenceCountType.OtherMember,
            LengthMember = innerSeqLenRef,
        };
      } else if (sequenceMemberType.ElementType is IStringType {
                     LengthSourceType: StringCountType.OtherMember,
                     LengthMember: { IsSequence: true } strSeqLenRef
                 }) {
        sequenceMemberType = sequenceMemberType with {
            LengthSourceType = SequenceCountType.OtherMember,
            LengthMember = strSeqLenRef,
        };
      }
    }

    var elementAlignStart = boundAttributes.GetElementAlignStart();
    var elementAlignEnd = boundAttributes.GetElementAlignEnd();
    if (elementAlignStart != null || elementAlignEnd != null) {
      sequenceMemberType = sequenceMemberType with {
          ElementAlignStart = elementAlignStart,
          ElementAlignEnd = elementAlignEnd,
      };
    }

    if (memberBetterSymbol.HasAttribute<StructOfArraysAttribute>()) {
      var updatedElemType = PopulateExternalSoaContainers_(
          sequenceMemberType.ElementType,
          seqTypeInfo.ElementTypeInfo,
          containerBetterSymbol.SymbolCache);

      sequenceMemberType = sequenceMemberType with {
          IsStructOfArrays = true,
          ElementType = updatedElemType,
      };
    }

    return sequenceMemberType;
  }

  private static IMemberType PopulateExternalSoaContainers_(
      IMemberType elemType,
      ITypeInfo? elemTypeInfo,
      BetterSymbolCache symbolCache) {
    if (elemType is ContainerMemberType {
            HasSoaHelpers: false,
            BitFieldBackingType: null,
            ExternalSoaContainer: null,
        } extElem &&
        elemTypeInfo?.TypeSymbol.AsNonNullable() is INamedTypeSymbol elemNamed &&
        elemNamed.HasAttribute<BinarySchemaAttribute>() &&
        !elemNamed.IsAbstract) {
      var extContainer = symbolCache.GetOrParseContainer(
          elemNamed,
          BinarySchemaContainerParser.Instance);
      return extElem with { ExternalSoaContainer = extContainer };
    }

    if (elemType is TupleMemberType tupleElem &&
        elemTypeInfo is ITupleTypeInfo tupleInfo) {
      var changed = false;
      var updated = new TupleElementModel[tupleElem.Elements.Count];
      for (var i = 0; i < tupleElem.Elements.Count; ++i) {
        var el = tupleElem.Elements[i];
        var elInfo = i < tupleInfo.Elements.Length ? tupleInfo.Elements[i].TypeInfo : null;
        if (el.MemberType != null) {
          var newMemberType = PopulateExternalSoaContainers_(el.MemberType, elInfo, symbolCache);
          if (!ReferenceEquals(newMemberType, el.MemberType)) {
            changed = true;
            updated[i] = el with { MemberType = newMemberType };
            continue;
          }
        }
        updated[i] = el;
      }

      if (changed) {
        return tupleElem with { Elements = updated.ToEquatableArray() };
      }
    }

    return elemType;
  }

  private static SequenceMemberType ParseInnerSequence_(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      ISequenceTypeInfo innerSeqTypeInfo,
      SequenceMemberType innerSeq) {
    var innerCountAttr = memberBetterSymbol.GetAttribute<InnerElementCountAttribute>();
    var innerRElemCountAttr = memberBetterSymbol.GetAttribute<InnerRElementCountAttribute>();
    var innerRSeqByteCountAttr = memberBetterSymbol.GetAttribute<InnerRSequenceByteCountAttribute>();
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
              innerSeq,
              isByteLength: false),
          _ => innerSeq,
      };
    } else if (innerRElemCountAttr != null) {
      innerSeq = ParseInnerOtherMember_(
          memberBetterSymbol,
          containerBetterSymbol,
          innerRElemCountAttr.OtherMemberName,
          innerSeq,
          isByteLength: false);
    } else if (innerRSeqByteCountAttr != null) {
      innerSeq = ParseInnerOtherMember_(
          memberBetterSymbol,
          containerBetterSymbol,
          innerRSeqByteCountAttr.OtherMemberName,
          innerSeq,
          isByteLength: true);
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
      SequenceMemberType innerSeq,
      bool isByteLength = false) {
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

    if (!isByteLength && otherTypeSymbol.IsType<IntegerType>()) {
      return innerSeq with {
          LengthSourceType = SequenceCountType.ImmediateValue,
          ImmediateLengthType = IntegerType.Undefined,
          LengthWidthChain = chain,
      };
    }

    var isSupportedInt = otherTypeInfo is IIntegerTypeInfo;
    var isSupportedIntSeq = otherTypeInfo is ISequenceTypeInfo {
        ArrayRank: 1,
        ElementTypeInfo: IIntegerTypeInfo { IsNullable: false }
    };
    if (isSupportedInt || isSupportedIntSeq) {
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
            IsByteLength = isByteLength,
        };
      }
    }

    return innerSeq;
  }
}
