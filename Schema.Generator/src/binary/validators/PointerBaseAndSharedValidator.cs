using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class PointerBaseAndSharedValidator : IValueMemberValidator {
  public static readonly Rule CANNOT_COMBINE_POINTER_BASE_MODES_RULE
      = new(
          "Pointer base modes cannot be combined",
          "Member '{0}' specifies multiple base options (Base, BaseQueue, SelfRelative) on the same attribute. At most one may be used.");

  public static readonly Rule SELF_RELATIVE_OFFSET_MUST_BE_LOCAL_RULE
      = new(
          "SelfRelative RAtPointer offset must be local to the same container",
          "Member '{0}' uses SelfRelative = true with a cross-container offset path. Use a local offset member or capture [RPosition] and pass Base instead.");

  public static readonly Rule AT_POSITION_BASE_MUST_BE_INTEGER_RULE
      = new(
          "Pointer Base must resolve to a non-nullable integer on read",
          "Member '{0}' uses Base on a read pointer attribute, but the Base target must be a non-nullable integer member.");

  public static readonly Rule SHARED_REQUIRES_POINTER_OR_POSITION_RULE
      = new(
          "[SharedReference] requires an out-of-line or section attribute",
          "Member '{0}' uses [SharedReference], which can only be combined with [RAtPointer], [RAtPointerOrNull], [PointersToElements*], or [WDeferWithin].");

  public static readonly Rule SHARED_REQUIRES_REFERENCE_TYPE_RULE
      = new(
          "[SharedReference] can only be used on reference types",
          "Member '{0}' uses [SharedReference], which requires a class container or string (or sequence of class containers/strings), not value types.");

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
    var atPos =
        (IAtPointerAttribute?) memberSymbol.GetAttribute<RAtPointerAttribute>() ??
        memberSymbol.GetAttribute<RAtPointerOrNullAttribute>();
    if (atPos == null) {
      return;
    }

    if (!string.IsNullOrWhiteSpace(atPos.Base) && atPos.SelfRelative) {
      memberSymbol.Report(CANNOT_COMBINE_POINTER_BASE_MODES_RULE);
    }

    if (atPos.SelfRelative &&
        atPos.OffsetName is { } offsetName &&
        offsetName.Contains('.')) {
      memberSymbol.Report(SELF_RELATIVE_OFFSET_MUST_BE_LOCAL_RULE);
    }

    if (valueMember.Offset?.BaseChain is { } baseChain) {
      ValidateReadBaseIsInteger_(memberSymbol, baseChain.RawPath);
    }
  }

  private static void ValidateWPointerToBase_(
      IBetterSymbol memberSymbol,
      ITypeInfo? typeInfo,
      ISchemaValueMember valueMember) {
    if (typeInfo?.Kind != SchemaTypeKind.INTEGER) {
      return;
    }

    var ptrAttr =
        (IWPointerToAttribute?) memberSymbol.GetAttribute<WPointerToAttribute>() ??
        memberSymbol.GetAttribute<WPointerToOrNullAttribute>();
    if (ptrAttr == null) {
      return;
    }

    var modeCount =
        (!string.IsNullOrWhiteSpace(ptrAttr.Base) ? 1 : 0) +
        (!string.IsNullOrWhiteSpace(ptrAttr.BaseQueue) ? 1 : 0) +
        (ptrAttr.SelfRelative ? 1 : 0);
    if (modeCount > 1) {
      memberSymbol.Report(CANNOT_COMBINE_POINTER_BASE_MODES_RULE);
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

    var modeCount =
        (ptrsModel.BaseChain != null ? 1 : 0) +
        (ptrsModel.BaseQueue != null ? 1 : 0) +
        (ptrsModel.SelfRelative ? 1 : 0);
    if (modeCount > 1) {
      memberSymbol.Report(CANNOT_COMBINE_POINTER_BASE_MODES_RULE);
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
        memberSymbol.HasAttribute<WDeferWithinAttribute>();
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
    var currentType = memberSymbol.Symbol.ContainingType;
    ITypeInfo? targetTypeInfo = null;
    var typeInfoParser = new TypeInfoParser();
    var segments = rawBasePath.Split('.');
    for (var i = 0; i < segments.Length; ++i) {
      if (currentType == null) {
        return;
      }

      if (!memberSymbol.SymbolCache
                       .FromType(currentType)
                       .TryGetMember(segments[i], out var segMemberSymbol)) {
        return;
      }

      typeInfoParser.ParseMember(segMemberSymbol.Symbol,
                                 out var segTypeSymbol,
                                 out var segTypeInfo);

      if (i == segments.Length - 1) {
        targetTypeInfo = segTypeInfo;
      } else {
        currentType = segTypeSymbol as Microsoft.CodeAnalysis.INamedTypeSymbol;
      }
    }

    if (targetTypeInfo is not IIntegerTypeInfo || targetTypeInfo.IsNullable) {
      memberSymbol.Report(AT_POSITION_BASE_MUST_BE_INTEGER_RULE);
    }
  }
}

