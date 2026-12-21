using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.attributes;

internal enum IfValidationStatus {
  OK,
  MULTIPLE_IF_ATTRIBUTES,
  TARGET_UNRESOLVED,
  TARGET_NOT_BOOL,
  TARGET_NOT_FLAGGABLE,
  TARGET_NOT_COMPARABLE,
  ORDERED_COMPARE_ON_BOOL,
  INCOMPATIBLE_ENUM_TYPE,
  INVALID_VALUE,
  VALUE_OUT_OF_RANGE,
  UNDEFINED_IMMEDIATE_TYPE,
}

internal static class IfConditionUtil {
  public static IfValidationStatus TryBind(
      IBetterSymbol memberSymbol,
      INamedTypeSymbol containerTypeSymbol,
      BetterSymbolCache symbolCache,
      MemberReferenceResolver resolver,
      out BoundIf? boundIf,
      out string? offendingAttrName) {
    boundIf = null;
    offendingAttrName = null;

    var ifAttr = memberSymbol.GetAttribute<IfAttribute>();
    var rIfAttr = memberSymbol.GetAttribute<RIfAttribute>();
    var rIfNotAttr = memberSymbol.GetAttribute<RIfNotAttribute>();
    var rIfFlagAttr = memberSymbol.GetAttribute<RIfFlagAttribute>();
    var rIfNotFlagAttr = memberSymbol.GetAttribute<RIfNotFlagAttribute>();

    var count = (ifAttr != null ? 1 : 0) +
                (rIfAttr != null ? 1 : 0) +
                (rIfNotAttr != null ? 1 : 0) +
                (rIfFlagAttr != null ? 1 : 0) +
                (rIfNotFlagAttr != null ? 1 : 0);
    if (count == 0) {
      return IfValidationStatus.OK;
    }

    if (count > 1) {
      return IfValidationStatus.MULTIPLE_IF_ATTRIBUTES;
    }

    if (ifAttr != null) {
      offendingAttrName = nameof(IfAttribute);
      if (ifAttr.ImmediateBooleanType == IntegerType.Undefined) {
        return IfValidationStatus.UNDEFINED_IMMEDIATE_TYPE;
      }

      boundIf = new BoundIf(
          IfSourceType.ImmediateValue,
          ifAttr.ImmediateBooleanType,
          null);
      return IfValidationStatus.OK;
    }

    if (rIfNotAttr != null) {
      offendingAttrName = nameof(RIfNotAttribute);
      if (!resolver.TryGetReadTimeOnlySourceRelativeToContainer(
              rIfNotAttr.OtherMemberName,
              out var targetRef)) {
        return IfValidationStatus.TARGET_UNRESOLVED;
      }

      if (!targetRef.IsBool || targetRef.IsNullable) {
        return IfValidationStatus.TARGET_NOT_BOOL;
      }

      boundIf = new BoundIf(
          IfSourceType.OtherMember,
          default,
          targetRef,
          IfConditionKind.BooleanFalse);
      return IfValidationStatus.OK;
    }

    if (rIfFlagAttr != null || rIfNotFlagAttr != null) {
      var isNotSet = rIfNotFlagAttr != null;
      var attrName = isNotSet ? nameof(RIfNotFlagAttribute) : nameof(RIfFlagAttribute);
      var otherMemberName = isNotSet
          ? rIfNotFlagAttr!.OtherMemberName
          : rIfFlagAttr!.OtherMemberName;
      var flagValue = isNotSet ? rIfNotFlagAttr!.Flag : rIfFlagAttr!.Flag;
      offendingAttrName = attrName;
      return TryBindFlag_(
          memberSymbol,
          containerTypeSymbol,
          symbolCache,
          resolver,
          attrName,
          otherMemberName,
          flagValue,
          isNotSet ? IfConditionKind.FlagNotSet : IfConditionKind.FlagSet,
          out boundIf);
    }

    // rIfAttr != null
    offendingAttrName = nameof(RIfAttribute);
    if (!resolver.TryGetReadTimeOnlySourceRelativeToContainer(
            rIfAttr!.OtherMemberName,
            out var rIfRef,
            out var rIfSymbol,
            out var rIfTypeInfo)) {
      return IfValidationStatus.TARGET_UNRESOLVED;
    }

    if (rIfAttr.ConditionKind == IfConditionKind.BooleanTrue) {
      if (!rIfRef.IsBool || rIfRef.IsNullable) {
        return IfValidationStatus.TARGET_NOT_BOOL;
      }

      boundIf = new BoundIf(
          IfSourceType.OtherMember,
          default,
          rIfRef,
          IfConditionKind.BooleanTrue);
      return IfValidationStatus.OK;
    }

    if (rIfRef.IsNullable ||
        rIfRef.PrimitiveType is SchemaPrimitiveType.Int128
                             or SchemaPrimitiveType.UInt128) {
      return IfValidationStatus.TARGET_NOT_COMPARABLE;
    }

    if (rIfRef.IsBool &&
        rIfAttr.CompareOp is not (IfCompare.Equal or IfCompare.NotEqual)) {
      return IfValidationStatus.ORDERED_COMPARE_ON_BOOL;
    }

    if (!HasCompatibleEnumConstant(memberSymbol, nameof(RIfAttribute), 2, rIfTypeInfo)) {
      return IfValidationStatus.INCOMPATIBLE_ENUM_TYPE;
    }

    var rIfMemberType = WrapTargetMemberType_(
        rIfSymbol,
        rIfTypeInfo,
        containerTypeSymbol,
        symbolCache);
    if (!UntilHelper.TryFormatSentinelLiteral(
            rIfAttr.CompareValue,
            rIfMemberType,
            out var compareLiteral,
            out var cmpSentinelStatus)) {
      return MapSentinelStatus_(cmpSentinelStatus, forFlags: false);
    }

    string? enumUnderlyingTypeName = null;
    if (rIfTypeInfo.TypeSymbol.AsNonNullable().IsEnum(out var enumUnderlying)) {
      enumUnderlyingTypeName = enumUnderlying.GetTypeName();
    }

    boundIf = new BoundIf(
        IfSourceType.OtherMember,
        default,
        rIfRef,
        IfConditionKind.Compare,
        rIfAttr.CompareOp,
        compareLiteral,
        enumUnderlyingTypeName);
    return IfValidationStatus.OK;
  }

  private static IfValidationStatus TryBindFlag_(
      IBetterSymbol memberSymbol,
      INamedTypeSymbol containerTypeSymbol,
      BetterSymbolCache symbolCache,
      MemberReferenceResolver resolver,
      string attrMetadataName,
      string otherMemberName,
      object? flagValue,
      IfConditionKind conditionKind,
      out BoundIf? boundIf) {
    boundIf = null;
    if (!resolver.TryGetReadTimeOnlySourceRelativeToContainer(
            otherMemberName,
            out var targetRef,
            out var targetSymbol,
            out var targetTypeInfo)) {
      return IfValidationStatus.TARGET_UNRESOLVED;
    }

    if ((!targetRef.IsInteger &&
         targetRef.PrimitiveType != SchemaPrimitiveType.Enum) ||
        targetRef.IsNullable ||
        targetRef.PrimitiveType is SchemaPrimitiveType.Int128
                                or SchemaPrimitiveType.UInt128) {
      return IfValidationStatus.TARGET_NOT_FLAGGABLE;
    }

    if (!HasCompatibleEnumConstant(memberSymbol, attrMetadataName, 1, targetTypeInfo)) {
      return IfValidationStatus.INCOMPATIBLE_ENUM_TYPE;
    }

    var targetMemberType = WrapTargetMemberType_(
        targetSymbol,
        targetTypeInfo,
        containerTypeSymbol,
        symbolCache);
    if (!UntilHelper.TryFormatSentinelLiteral(
            flagValue,
            targetMemberType,
            out var literal,
            out var sentinelStatus)) {
      return MapSentinelStatus_(sentinelStatus, forFlags: true);
    }

    boundIf = new BoundIf(
        IfSourceType.OtherMember,
        default,
        targetRef,
        conditionKind,
        CompareLiteral: literal);
    return IfValidationStatus.OK;
  }

  private static IMemberType WrapTargetMemberType_(
      IBetterSymbol targetSymbol,
      ITypeInfo targetTypeInfo,
      INamedTypeSymbol containerTypeSymbol,
      BetterSymbolCache symbolCache) {
    var baseType = MemberReferenceUtil.WrapTypeInfoWithMemberType(
        targetTypeInfo,
        containerTypeSymbol,
        symbolCache);
    return PrimitiveMemberParser.ApplyElementFormats(
        targetSymbol,
        targetTypeInfo,
        baseType);
  }

  internal static bool HasCompatibleEnumConstant(
      IBetterSymbol memberSymbol,
      string attrMetadataName,
      int argIndex,
      ITypeInfo targetTypeInfo,
      AttributeData? specificAttrData = null) {
    var targetNonNull = targetTypeInfo.TypeSymbol.AsNonNullable();
    if (targetNonNull.TypeKind != TypeKind.Enum) {
      return true;
    }

    var attrData = specificAttrData ?? memberSymbol.Symbol.GetAttributes().FirstOrDefault(
        a => a.AttributeClass?.Name == attrMetadataName);
    if (attrData == null || attrData.ConstructorArguments.Length <= argIndex) {
      return true;
    }

    var arg = attrData.ConstructorArguments[argIndex];
    if (arg.Kind == TypedConstantKind.Enum && arg.Type != null) {
      return SymbolEqualityComparer.Default.Equals(arg.Type, targetNonNull);
    }

    return true;
  }

  private static IfValidationStatus MapSentinelStatus_(
      UntilHelper.SentinelParseStatus status,
      bool forFlags)
    => status switch {
        UntilHelper.SentinelParseStatus.OUT_OF_RANGE => IfValidationStatus.VALUE_OUT_OF_RANGE,
        UntilHelper.SentinelParseStatus.UNSUPPORTED_ELEMENT_TYPE => forFlags
            ? IfValidationStatus.TARGET_NOT_FLAGGABLE
            : IfValidationStatus.TARGET_NOT_COMPARABLE,
        _ => IfValidationStatus.INVALID_VALUE,
    };
}
