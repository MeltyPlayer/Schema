using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.attributes;

internal enum HasValueFlagValidationStatus {
  OK,
  REQUIRES_INTEGER_OR_ENUM,
  CANNOT_BE_READONLY,
  TARGET_NOT_NULLABLE,
  INCOMPATIBLE_ENUM_TYPE,
  INVALID_FLAG_VALUE,
  FLAG_OUT_OF_RANGE,
  ZERO_FLAG_VALUE,
  OVERLAPPING_FLAG_BITS,
}

internal static class HasValueFlagUtil {
  public static HasValueFlagValidationStatus TryBindAll(
      IBetterSymbol memberSymbol,
      ITypeInfo? memberTypeInfo,
      IMemberType memberType,
      MemberReferenceResolver resolver,
      out EquatableArray<HasValueFlagEntry> entries) {
    entries = default;

    var rawAttrs = CollectFlagAttributes_(memberSymbol);
    if (rawAttrs.Count == 0) {
      return HasValueFlagValidationStatus.OK;
    }

    if (memberTypeInfo is not (IIntegerTypeInfo or IEnumTypeInfo) ||
        memberTypeInfo.IsNullable ||
        memberType is not IntegerMemberType intMember ||
        intMember.PrimitiveType is SchemaPrimitiveType.Boolean
                                or SchemaPrimitiveType.Char
                                or SchemaPrimitiveType.Int128
                                or SchemaPrimitiveType.UInt128 ||
        (intMember.PrimitiveType != SchemaPrimitiveType.Enum &&
         memberTypeInfo is IIntegerTypeInfo { IntegerType: IntegerType.Undefined })) {
      return HasValueFlagValidationStatus.REQUIRES_INTEGER_OR_ENUM;
    }

    if (memberTypeInfo.IsReadOnly) {
      return HasValueFlagValidationStatus.CANNOT_BE_READONLY;
    }

    var storagePrimitive = ResolveFlagComputePrimitive_(intMember);
    var computeMemberType = new IntegerMemberType(
        PrimitiveType: storagePrimitive,
        IsReadOnly: false,
        IsNullable: false,
        UseAltFormat: intMember.UseAltFormat,
        AltFormat: intMember.AltFormat,
        EnumQualifiedName: "",
        SizeOfStream: false,
        LengthOfStringMembers: EquatableArray<IMemberReference>.Empty,
        LengthOfSequenceMembers: EquatableArray<IMemberReference>.Empty,
        AccessChainToSizeOf: null,
        PointerToAttribute: null);
    var wireMaskType = intMember.UseAltFormat
        ? intMember.AltFormat
        : storagePrimitive.AsNumberType();

    var bound = new List<HasValueFlagEntry>(rawAttrs.Count);
    ulong usedBits = 0;
    var firstStatus = HasValueFlagValidationStatus.OK;

    foreach (var (attrData, flagValue, otherMemberName, expectNull) in rawAttrs) {
      var attrName = expectNull
          ? nameof(WIsNullFlagAttribute)
          : nameof(WHasValueFlagAttribute);
      if (!IfConditionUtil.HasCompatibleEnumConstant(
              memberSymbol,
              attrName,
              0,
              memberTypeInfo,
              attrData)) {
        if (firstStatus == HasValueFlagValidationStatus.OK) {
          firstStatus = HasValueFlagValidationStatus.INCOMPATIBLE_ENUM_TYPE;
        }
        continue;
      }

      if (!UntilHelper.TryFormatSentinelLiteral(
              flagValue,
              computeMemberType,
              out var flagLiteral,
              out var sentinelStatus) ||
          !TryExtractFlagBits_(flagValue, wireMaskType, out var flagBits)) {
        if (firstStatus == HasValueFlagValidationStatus.OK) {
          firstStatus = sentinelStatus == UntilHelper.SentinelParseStatus.OUT_OF_RANGE
              ? HasValueFlagValidationStatus.FLAG_OUT_OF_RANGE
              : HasValueFlagValidationStatus.INVALID_FLAG_VALUE;
        }
        continue;
      }

      if (flagBits == 0) {
        if (firstStatus == HasValueFlagValidationStatus.OK) {
          firstStatus = HasValueFlagValidationStatus.ZERO_FLAG_VALUE;
        }
        continue;
      }

      if ((usedBits & flagBits) != 0) {
        if (firstStatus == HasValueFlagValidationStatus.OK) {
          firstStatus = HasValueFlagValidationStatus.OVERLAPPING_FLAG_BITS;
        }
        continue;
      }
      usedBits |= flagBits;

      if (!resolver.TryGetWriteTargetRelativeToContainer(
              otherMemberName,
              out var targetRef)) {
        continue;
      }

      if (!targetRef.IsNullable) {
        if (firstStatus == HasValueFlagValidationStatus.OK) {
          firstStatus = HasValueFlagValidationStatus.TARGET_NOT_NULLABLE;
        }
        continue;
      }

      bound.Add(new HasValueFlagEntry(targetRef, expectNull, flagLiteral!, flagBits));
    }

    entries = bound.ToEquatableArray();
    return firstStatus;
  }

  public static SchemaPrimitiveType ResolveFlagComputePrimitive_(IIntegerMemberType intMember) {
    if (intMember.PrimitiveType == SchemaPrimitiveType.Enum) {
      return (intMember.EnumUnderlyingByteSize, intMember.EnumIsSigned) switch {
          (1, true)  => SchemaPrimitiveType.SByte,
          (1, false) => SchemaPrimitiveType.Byte,
          (2, true)  => SchemaPrimitiveType.Int16,
          (2, false) => SchemaPrimitiveType.UInt16,
          (4, true)  => SchemaPrimitiveType.Int32,
          (4, false) => SchemaPrimitiveType.UInt32,
          (8, true)  => SchemaPrimitiveType.Int64,
          (8, false) => SchemaPrimitiveType.UInt64,
          _          => SchemaPrimitiveType.UInt32,
      };
    }

    return intMember.PrimitiveType;
  }

  private static List<(AttributeData AttrData, object? FlagValue, string OtherMemberName, bool ExpectNull)>
      CollectFlagAttributes_(IBetterSymbol memberSymbol) {
    var container = memberSymbol.Symbol.ContainingType;
    var list = new List<(AttributeData, object?, string, bool)>();
    foreach (var attrData in memberSymbol.Symbol.GetAttributes()) {
      var cls = attrData.AttributeClass;
      if (cls == null) {
        continue;
      }

      var isHasValueFlag = cls.IsAttribute<WHasValueFlagAttribute>();
      var isIsNullFlag = !isHasValueFlag && cls.IsAttribute<WIsNullFlagAttribute>();
      if (!isHasValueFlag && !isIsNullFlag) {
        continue;
      }

      var flagValue = attrData.ConstructorArguments.Length > 0
          ? attrData.ConstructorArguments[0].Value
          : null;
      var otherMemberName = AttributeUtil.GetStringMemberPathArgument(
          attrData,
          1,
          container) ?? string.Empty;
      list.Add((attrData, flagValue, otherMemberName, isIsNullFlag));
    }
    return list;
  }

  private static bool TryExtractFlagBits_(
      object? value,
      NumberType wireMaskType,
      out ulong bits) {
    ulong rawBits;
    switch (value) {
      case sbyte v:
        rawBits = unchecked((ulong) (long) v);
        break;
      case byte v:
        rawBits = v;
        break;
      case short v:
        rawBits = unchecked((ulong) (long) v);
        break;
      case ushort v:
        rawBits = v;
        break;
      case int v:
        rawBits = unchecked((ulong) (long) v);
        break;
      case uint v:
        rawBits = v;
        break;
      case long v:
        rawBits = unchecked((ulong) v);
        break;
      case ulong v:
        rawBits = v;
        break;
      default:
        bits = 0;
        return false;
    }

    bits = wireMaskType switch {
        NumberType.Byte or NumberType.SByte => rawBits & 0xFFUL,
        NumberType.Int16 or NumberType.UInt16 => rawBits & 0xFFFFUL,
        NumberType.Int24 or NumberType.UInt24 => rawBits & 0xFFFFFFUL,
        NumberType.Int32 or NumberType.UInt32 => rawBits & 0xFFFFFFFFUL,
        _ => rawBits,
    };
    return true;
  }
}
