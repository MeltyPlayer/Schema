using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class PointerBaseAndSharedValidator : IValueMemberValidator {
  public static readonly Rule CANNOT_COMBINE_POINTER_BASE_MODES_RULE
      = new(
          "Pointer base modes cannot be combined",
          "Member '{0}' specifies multiple incompatible addressing modes (Base, BaseDeferred, BaseLabel, SelfRelative, FromEnd, Resolver) on the same attribute. At most one may be used.");

  public static readonly Rule CANNOT_COMBINE_POINTER_ATTRIBUTES_RULE
      = new(
          "Member cannot combine multiple write pointer attributes",
          "Member '{0}' specifies multiple write pointer attributes ([WPointerTo*], [WPointerToLabel*], or [WPointerToDeferred*]). Only one may be used.");

  public static readonly Rule CONFLICTING_POINTER_ORIGIN_RULE
      = new(
          "PointerOrigin and PointerOriginMember cannot both be specified",
          "Member '{0}' specifies both a non-zero PointerOrigin and PointerOriginMember. Specify at most one.");

  public static readonly Rule INVALID_POINTER_ORIGIN_MEMBER_RULE
      = new(
          "PointerOriginMember must resolve to a non-nullable integer",
          "Member '{0}' specifies PointerOriginMember that must resolve to a non-empty, non-nullable integer member.");

  public static readonly Rule READ_NEW_PARENT_ORIGIN_RULE
      = new(
          "PointerOriginMember cannot reference Parent in ReadNew type",
          "Member '{0}' is in a ReadNew type and cannot reference Parent.* in PointerOriginMember.");

  public static readonly Rule INVALID_NULL_CONDITION_MEMBER_RULE
      = new(
          "NullWhen/NullIfNot must resolve to a non-nullable bool",
          "Member '{0}' specifies NullWhen or NullIfNot that must resolve to a non-empty, non-nullable boolean member or property.");

  public static readonly Rule POINTER_RESOLVER_MUST_IMPLEMENT_INTERFACE_RULE
      = new(
          "Pointer Resolver must implement ISchemaPointerResolver<T>",
          "Member '{0}' specifies a Resolver that must implement schema.binary.ISchemaPointerResolver<TAddress>.");

  public static readonly Rule CANNOT_COMBINE_AT_POINTER_ATTRIBUTES_RULE
      = new(
          "Member cannot have both [RAtPointer] and [RAtPointerOrNull]",
          "Member '{0}' cannot combine [RAtPointer] and [RAtPointerOrNull].");

  public static readonly Rule SELF_RELATIVE_OFFSET_MUST_BE_LOCAL_RULE
      = new(
          "SelfRelative RAtPointer offset must be local to the same container",
          "Member '{0}' uses SelfRelative = true with a cross-container offset path. Use a local offset member or capture [RPosition] and pass Base instead.");

  public static readonly Rule SELF_RELATIVE_OFFSET_MUST_BE_SERIALIZED_RULE
      = new(
          "SelfRelative RAtPointer offset must refer to a serialized member",
          "Member '{0}' uses SelfRelative = true with an offset that is marked [Ignore], [InjectFromContext], or [RPosition].");

  public static readonly Rule AT_POINTER_OFFSET_MUST_BE_INTEGER_RULE
      = new(
          "Pointer offset target must resolve to a non-nullable supported integer",
          "Member '{0}' uses a pointer offset member that must be a non-nullable supported integer.");

  public static readonly Rule AT_POSITION_BASE_MUST_BE_INTEGER_RULE
      = new(
          "Pointer Base must resolve to a non-nullable integer on read",
          "Member '{0}' uses Base on a read pointer attribute, but the Base target must be a non-nullable integer member.");

  public static readonly Rule SHARED_REQUIRES_POINTER_OR_POSITION_RULE
      = new(
          "[SharedReference] requires an out-of-line or section attribute",
          "Member '{0}' uses [SharedReference], which can only be combined with [RAtPointer], [RAtPointerOrNull], [PointersToElements*], or [WDeferTo].");

  public static readonly Rule SHARED_REQUIRES_REFERENCE_TYPE_RULE
      = new(
          "[SharedReference] can only be used on reference types",
          "Member '{0}' uses [SharedReference], which requires a class container or string (or sequence of class containers/strings), not value types.");

  public static readonly Rule INDEXED_AT_POINTER_INDEX_MUST_BE_INTEGER_RULE
      = new(
          "[RAtPointer] Index must resolve to a non-nullable integer",
          "Member '{0}' specifies [RAtPointer*].Index, which must resolve to a non-empty, non-nullable integer member.");

  public static readonly Rule INDEXED_AT_POINTER_STRIDE_REQUIRES_INDEX_RULE
      = new(
          "[RAtPointer] Stride requires Index",
          "Member '{0}' specifies [RAtPointer*].Stride without setting Index.");

  public static readonly Rule INDEXED_AT_POINTER_CANNOT_COMBINE_WITH_SEQUENCE_OFFSET_RULE
      = new(
          "[RAtPointer] Index cannot be combined with sequence offsets",
          "Member '{0}' cannot specify [RAtPointer*].Index when the offset member is already a sequence.");

  public static readonly Rule INDEXED_AT_POINTER_UNABLE_TO_INFER_STRIDE_RULE
      = new(
          "[RAtPointer] Stride could not be inferred for Index",
          "Member '{0}' uses [RAtPointer*].Index without Stride, but the target size could not be inferred statically. Specify Stride explicitly.");

  public static readonly Rule INDEXED_AT_POINTER_CANNOT_USE_PARENT_IN_READ_NEW_RULE
      = new(
          "[RAtPointer] Index cannot reference Parent in ReadNew type",
          "Member '{0}' is in a ReadNew type and cannot reference Parent.* in [RAtPointer*].Index.");

  public static readonly Rule INDEXED_AT_POINTER_NOT_ALLOWED_ON_CONVERTIBLE_RULE
      = new(
          "Indexed [RAtPointer] cannot be used on IBinaryConvertible",
          "Member '{0}' uses [RAtPointer*].Index/Stride, which is read-only and cannot be used on an IBinarySerializable/IBinaryConvertible container.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    ValidateAtPositionBase_(memberSymbol, valueMember);
    ValidateWPointerToBase_(memberSymbol, typeInfo, valueMember);
    ValidatePointersToElementsBase_(memberSymbol, valueMember);
    ValidateShared_(memberSymbol, valueMember);
  }

  private static void ValidateAtPositionBase_(
      IBetterSymbol memberSymbol,
      ISchemaValueMember valueMember) {
    var hasAtPtr = memberSymbol.HasAttribute<RAtPointerAttribute>();
    var hasAtPtrOrNull = memberSymbol.HasAttribute<RAtPointerOrNullAttribute>();
    if (hasAtPtr && hasAtPtrOrNull) {
      memberSymbol.Report(CANNOT_COMBINE_AT_POINTER_ATTRIBUTES_RULE);
      return;
    }

    var atPos =
        (IAtPointerAttribute?) memberSymbol.GetAttribute<RAtPointerAttribute>() ??
        memberSymbol.GetAttribute<RAtPointerOrNullAttribute>();
    if (atPos == null) {
      return;
    }

    var readModeCount =
        (!string.IsNullOrWhiteSpace(atPos.Base) ? 1 : 0) +
        (!string.IsNullOrWhiteSpace(atPos.Resolver) ? 1 : 0) +
        (atPos.SelfRelative ? 1 : 0) +
        (atPos.FromEnd ? 1 : 0);
    if (readModeCount > 1) {
      memberSymbol.Report(CANNOT_COMBINE_POINTER_BASE_MODES_RULE);
    }

    if (valueMember.Offset is {
            ResolverChain: not null,
            ResolverAddressTypeQualifiedName: null
        }) {
      memberSymbol.Report(POINTER_RESOLVER_MUST_IMPLEMENT_INTERFACE_RULE);
    }

    if (atPos.OffsetName is { } offsetName) {
      if (atPos.SelfRelative && offsetName.Contains('.')) {
        memberSymbol.Report(SELF_RELATIVE_OFFSET_MUST_BE_LOCAL_RULE);
      } else if (TryResolveMemberPath_(
                     memberSymbol,
                     offsetName,
                     out var offsetSymbol,
                     out var offsetTypeInfo)) {
        var isValidOffset = valueMember.MemberType is ISequenceMemberType
            ? IsSupportedNonNullableInteger_(offsetTypeInfo) ||
              IsSupportedNonNullableIntegerSequence_(offsetTypeInfo)
            : IsSupportedNonNullableInteger_(offsetTypeInfo);
        if (!isValidOffset) {
          memberSymbol.Report(AT_POINTER_OFFSET_MUST_BE_INTEGER_RULE);
        }

        if (atPos.SelfRelative &&
            (offsetSymbol.HasAttribute<InjectFromContextAttribute>() ||
             offsetSymbol.HasAttribute<IgnoreAttribute>() ||
             offsetSymbol.HasAttribute<RPositionAttribute>())) {
          memberSymbol.Report(SELF_RELATIVE_OFFSET_MUST_BE_SERIALIZED_RULE);
        }
      }
    }

    if (valueMember.Offset?.BaseChain is { } baseChain) {
      ValidateReadBaseIsInteger_(memberSymbol, baseChain.RawPath);
    }

    if (valueMember.Offset is { } off) {
      if (off.HasIndexedRAtPointerOnConvertible) {
        memberSymbol.Report(INDEXED_AT_POINTER_NOT_ALLOWED_ON_CONVERTIBLE_RULE);
      }
      if (off.HasStrideWithoutIndex) {
        memberSymbol.Report(INDEXED_AT_POINTER_STRIDE_REQUIRES_INDEX_RULE);
      }
      if (off.HasIndexOnSequenceOffset) {
        memberSymbol.Report(INDEXED_AT_POINTER_CANNOT_COMBINE_WITH_SEQUENCE_OFFSET_RULE);
      }
      if (off.IsInvalidIndexTarget) {
        memberSymbol.Report(INDEXED_AT_POINTER_INDEX_MUST_BE_INTEGER_RULE);
      }
      if (off.IsReadNewParentIndexError) {
        memberSymbol.Report(INDEXED_AT_POINTER_CANNOT_USE_PARENT_IN_READ_NEW_RULE);
      }
      if (off.IsUnableToInferStride) {
        memberSymbol.Report(INDEXED_AT_POINTER_UNABLE_TO_INFER_STRIDE_RULE);
      }
      if (off.HasConflictingOrigin) {
        memberSymbol.Report(CONFLICTING_POINTER_ORIGIN_RULE);
      }
      if (off.HasInvalidOriginMember) {
        memberSymbol.Report(INVALID_POINTER_ORIGIN_MEMBER_RULE);
      }
      if (off.IsReadNewParentOriginError) {
        memberSymbol.Report(READ_NEW_PARENT_ORIGIN_RULE);
      }
    }
  }

  private static void ValidateWPointerToBase_(
      IBetterSymbol memberSymbol,
      ITypeInfo? typeInfo,
      ISchemaValueMember valueMember) {
    if (typeInfo?.Kind != SchemaTypeKind.INTEGER &&
        typeInfo is not ISequenceTypeInfo {
            ElementTypeInfo: IIntegerTypeInfo
        }) {
      return;
    }

    var ptrAttr =
        (IWPointerToAttribute?) memberSymbol.GetAttribute<WPointerToAttribute>() ??
        memberSymbol.GetAttribute<WPointerToOrNullAttribute>();
    var keyedPtr = (valueMember.MemberType as IIntegerMemberType)?.KeyedPointer;

    if (ptrAttr != null && keyedPtr != null) {
      memberSymbol.Report(CANNOT_COMBINE_POINTER_ATTRIBUTES_RULE);
      return;
    }

    if (keyedPtr != null) {
      if (keyedPtr.HasMultipleKeyedPointers) {
        memberSymbol.Report(CANNOT_COMBINE_POINTER_ATTRIBUTES_RULE);
        return;
      }

      var hasInvalidBaseDeferred = false;
      var hasBaseDeferred = false;
      var hasBaseLabel = false;
      foreach (var attrData in memberSymbol.Symbol.GetAttributes()) {
        var cls = attrData.AttributeClass;
        if (cls != null &&
            (cls.IsAttribute<WPointerToLabelAttribute>() ||
             cls.IsAttribute<WPointerToLabelOrNullAttribute>() ||
             cls.IsAttribute<WPointerToDeferredAttribute>() ||
             cls.IsAttribute<WPointerToDeferredOrNullAttribute>())) {
          SchemaKeyParser.TryParseBaseDeferredNamedArg(
              attrData,
              out hasBaseDeferred,
              out _,
              out hasInvalidBaseDeferred);
          SchemaKeyParser.TryParseBaseLabelNamedArg(
              attrData,
              out hasBaseLabel,
              out _,
              out _);
          break;
        }
      }

      if (hasInvalidBaseDeferred) {
        memberSymbol.Report(DeferredValidator.DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE);
      }

      var kModeCount =
          (keyedPtr.AccessChainToBaseMember != null ? 1 : 0) +
          (hasBaseDeferred ? 1 : 0) +
          (hasBaseLabel ? 1 : 0) +
          (keyedPtr.SelfRelative ? 1 : 0);
      if (kModeCount > 1) {
        memberSymbol.Report(CANNOT_COMBINE_POINTER_BASE_MODES_RULE);
      }

      if (keyedPtr.HasConflictingOrigin) {
        memberSymbol.Report(CONFLICTING_POINTER_ORIGIN_RULE);
      }
      if (keyedPtr.HasInvalidOriginMember) {
        memberSymbol.Report(INVALID_POINTER_ORIGIN_MEMBER_RULE);
      }
      if (keyedPtr.HasInvalidNullWhen || keyedPtr.HasInvalidNullIfNot) {
        memberSymbol.Report(INVALID_NULL_CONDITION_MEMBER_RULE);
      }
      return;
    }

    if (ptrAttr == null) {
      return;
    }

    var hasBaseDeferredArg = false;
    var hasInvalidBaseDeferredArg = false;
    var hasBaseLabelArg = false;
    foreach (var attrData in memberSymbol.Symbol.GetAttributes()) {
      var cls = attrData.AttributeClass;
      if (cls != null &&
          (cls.IsAttribute<WPointerToAttribute>() ||
           cls.IsAttribute<WPointerToOrNullAttribute>())) {
        SchemaKeyParser.TryParseBaseDeferredNamedArg(
            attrData,
            out hasBaseDeferredArg,
            out _,
            out hasInvalidBaseDeferredArg);
        SchemaKeyParser.TryParseBaseLabelNamedArg(
            attrData,
            out hasBaseLabelArg,
            out _,
            out _);
        break;
      }
    }

    if (hasInvalidBaseDeferredArg) {
      memberSymbol.Report(DeferredValidator.DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE);
    }

    var modeCount =
        (!string.IsNullOrWhiteSpace(ptrAttr.Base) ? 1 : 0) +
        (hasBaseDeferredArg ? 1 : 0) +
        (hasBaseLabelArg ? 1 : 0) +
        (ptrAttr.SelfRelative ? 1 : 0);
    if (modeCount > 1) {
      memberSymbol.Report(CANNOT_COMBINE_POINTER_BASE_MODES_RULE);
    }

    var boundPtr = (valueMember.MemberType as IIntegerMemberType)?.PointerToAttribute
        ?? ((valueMember.MemberType as ISequenceMemberType)?.ElementType as IIntegerMemberType)?.PointerToAttribute;
    if (boundPtr != null) {
      if (boundPtr.HasConflictingOrigin) {
        memberSymbol.Report(CONFLICTING_POINTER_ORIGIN_RULE);
      }
      if (boundPtr.HasInvalidOriginMember) {
        memberSymbol.Report(INVALID_POINTER_ORIGIN_MEMBER_RULE);
      }
      if (boundPtr.HasInvalidNullWhen || boundPtr.HasInvalidNullIfNot) {
        memberSymbol.Report(INVALID_NULL_CONDITION_MEMBER_RULE);
      }
    }
  }

  private static void ValidatePointersToElementsBase_(
      IBetterSymbol memberSymbol,
      ISchemaValueMember valueMember) {
    if (valueMember.MemberType is not ISequenceMemberType {
            PointersToElements: { } ptrsModel
        }) {
      return;
    }

    var hasBaseDeferredArg = false;
    var hasBaseLabelArg = false;
    foreach (var attrData in memberSymbol.Symbol.GetAttributes()) {
      var cls = attrData.AttributeClass;
      if (cls != null &&
          (cls.IsAttribute<PointersToElementsAttribute>() ||
           cls.IsAttribute<PointersToElementsOrNullAttribute>())) {
        SchemaKeyParser.TryParseBaseDeferredNamedArg(
            attrData,
            out hasBaseDeferredArg,
            out _,
            out var hasInvalidBaseDeferred);
        if (hasInvalidBaseDeferred) {
          memberSymbol.Report(DeferredValidator.DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE);
        }
        SchemaKeyParser.TryParseBaseLabelNamedArg(
            attrData,
            out hasBaseLabelArg,
            out _,
            out _);
        break;
      }
    }

    var modeCount =
        (ptrsModel.BaseChain != null ? 1 : 0) +
        (hasBaseDeferredArg || !ptrsModel.BaseDeferred.IsEmpty ? 1 : 0) +
        (hasBaseLabelArg || !ptrsModel.BaseLabel.IsEmpty ? 1 : 0) +
        (ptrsModel.ResolverChain != null ? 1 : 0) +
        (ptrsModel.SelfRelative ? 1 : 0) +
        (ptrsModel.FromEnd ? 1 : 0);
    if (modeCount > 1) {
      memberSymbol.Report(CANNOT_COMBINE_POINTER_BASE_MODES_RULE);
    }

    if (ptrsModel.HasConflictingOrigin) {
      memberSymbol.Report(CONFLICTING_POINTER_ORIGIN_RULE);
    }
    if (ptrsModel.HasInvalidOriginMember) {
      memberSymbol.Report(INVALID_POINTER_ORIGIN_MEMBER_RULE);
    }
    if (ptrsModel.IsReadNewParentOriginError) {
      memberSymbol.Report(READ_NEW_PARENT_ORIGIN_RULE);
    }

    if (ptrsModel.ResolverChain != null &&
        ptrsModel.ResolverAddressTypeQualifiedName == null) {
      memberSymbol.Report(POINTER_RESOLVER_MUST_IMPLEMENT_INTERFACE_RULE);
    }

    if (ptrsModel.BaseChain is { } baseChain &&
        (ptrsModel.IsReadOnly ||
         memberSymbol.Symbol.ContainingType.IsBinaryDeserializable())) {
      ValidateReadBaseIsInteger_(memberSymbol, baseChain.RawPath);
    }
  }

  private static void ValidateShared_(
      IBetterSymbol memberSymbol,
      ISchemaValueMember valueMember) {
    if (!memberSymbol.HasAttribute<SharedReferenceAttribute>()) {
      return;
    }

    var hasSupportedAttr =
        memberSymbol.HasAttribute<RAtPointerAttribute>() ||
        memberSymbol.HasAttribute<RAtPointerOrNullAttribute>() ||
        memberSymbol.HasAttribute<PointersToElementsAttribute>() ||
        memberSymbol.HasAttribute<PointersToElementsOrNullAttribute>() ||
        memberSymbol.HasAttribute<RPointersToElementsAttribute>() ||
        memberSymbol.HasAttribute<RPointersToElementsOrNullAttribute>() ||
        memberSymbol.Symbol.HasAttribute<WDeferToAttribute>();
    if (!hasSupportedAttr) {
      memberSymbol.Report(SHARED_REQUIRES_POINTER_OR_POSITION_RULE);
      return;
    }

    var targetType = valueMember.MemberType;
    if (targetType is ISequenceMemberType seqType) {
      if (seqType.PointersToElements == null) {
        memberSymbol.Report(SHARED_REQUIRES_POINTER_OR_POSITION_RULE);
        return;
      }

      targetType = seqType.ElementType;
    }

    if (targetType is IGenericMemberType genericType) {
      targetType = genericType.ConstraintType ?? genericType;
    }

    var isSupportedRefType =
        targetType is IStringType or IContainerMemberType { IsStruct: false };
    if (!isSupportedRefType) {
      memberSymbol.Report(SHARED_REQUIRES_REFERENCE_TYPE_RULE);
    }
  }

  private static void ValidateReadBaseIsInteger_(
      IBetterSymbol memberSymbol,
      string rawBasePath) {
    if (!TryResolveMemberPath_(
            memberSymbol,
            rawBasePath,
            out _,
            out var targetTypeInfo)) {
      return;
    }

    if (!IsSupportedNonNullableInteger_(targetTypeInfo)) {
      memberSymbol.Report(AT_POSITION_BASE_MUST_BE_INTEGER_RULE);
    }
  }

  private static bool IsSupportedNonNullableInteger_(ITypeInfo? typeInfo)
    => typeInfo is IIntegerTypeInfo {
           IntegerType: not IntegerType.Undefined,
           IsNullable: false
       };

  private static bool IsSupportedNonNullableIntegerSequence_(ITypeInfo? typeInfo)
    => typeInfo is ISequenceTypeInfo {
           ArrayRank: 1,
           IsNullable: false,
           SequenceType: SequenceType.MUTABLE_ARRAY
                      or SequenceType.IMMUTABLE_ARRAY
                      or SequenceType.MUTABLE_LIST
                      or SequenceType.READ_ONLY_LIST
                      or SequenceType.MEMORY
                      or SequenceType.READ_ONLY_MEMORY,
           ElementTypeInfo: IIntegerTypeInfo {
               IntegerType: not IntegerType.Undefined,
               IsNullable: false
           }
       };

  private static bool TryResolveMemberPath_(
      IBetterSymbol memberSymbol,
      string rawPath,
      out IBetterSymbol resolvedSymbol,
      out ITypeInfo? resolvedTypeInfo)
    => MemberPathResolver.TryResolveMemberPath(
        memberSymbol,
        rawPath,
        out resolvedSymbol,
        out resolvedTypeInfo);
}

