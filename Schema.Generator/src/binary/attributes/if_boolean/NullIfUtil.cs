using System;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.codegen;
using schema.binary.parser;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.attributes;

internal enum NullIfValidationStatus {
  OK,
  REQUIRES_NULLABLE_TYPE,
  UNSUPPORTED_TARGET_TYPE,
  ORDERED_COMPARE_UNSUPPORTED,
  REQUIRES_SENTINEL,
  INCOMPATIBLE_ENUM_TYPE,
  INVALID_VALUE,
  VALUE_OUT_OF_RANGE,
}

internal static class NullIfUtil {
  public static NullIfValidationStatus TryBind(
      IBetterSymbol memberSymbol,
      ITypeInfo? memberTypeInfo,
      IMemberType memberType,
      out NullIfModel? model) {
    model = null;
    var attr = memberSymbol.GetAttribute<NullIfAttribute>();
    if (attr == null) {
      return NullIfValidationStatus.OK;
    }

    if (memberTypeInfo == null || !memberTypeInfo.IsNullable) {
      return NullIfValidationStatus.REQUIRES_NULLABLE_TYPE;
    }

    if (memberTypeInfo is ISequenceTypeInfo ||
        memberType is not IPrimitiveMemberType primType ||
        primType.PrimitiveType is SchemaPrimitiveType.Undefined
                               or SchemaPrimitiveType.Int128
                               or SchemaPrimitiveType.UInt128 ||
        primType.DynamicFormatNumberChain != null ||
        (primType is IIntegerMemberType intCheck &&
         (intCheck.DynamicFormatWidthChain != null ||
          intCheck.BomBigEndian != null)) ||
        (primType is IFloatMemberType { FixedPoint: not null })) {
      return NullIfValidationStatus.UNSUPPORTED_TARGET_TYPE;
    }

    var isOrdered = attr.CompareOp is not (IfCompare.Equal or IfCompare.NotEqual);
    if (attr.CompareValue == null) {
      return NullIfValidationStatus.INVALID_VALUE;
    }

    if (attr.Sentinel == null) {
      return isOrdered
          ? NullIfValidationStatus.REQUIRES_SENTINEL
          : NullIfValidationStatus.INVALID_VALUE;
    }

    if (primType is IFloatMemberType floatType) {
      return TryBindFloat_(
          floatType.PrimitiveType,
          attr,
          isOrdered,
          out model);
    }

    if (primType.PrimitiveType == SchemaPrimitiveType.Boolean) {
      return TryBindBool_(primType, attr, isOrdered, out model);
    }

    if (primType.PrimitiveType == SchemaPrimitiveType.Enum) {
      return TryBindEnum_(
          memberSymbol,
          memberTypeInfo,
          primType,
          attr,
          out model);
    }

    return TryBindScalarIntOrChar_(primType, attr, out model);
  }

  private static NullIfValidationStatus TryBindFloat_(
      SchemaPrimitiveType primitiveType,
      NullIfAttribute attr,
      bool isOrdered,
      out NullIfModel? model) {
    model = null;
    if (!TryFormatFloatingLiteral_(
            attr.CompareValue!,
            primitiveType,
            out var cmpLit,
            out var cmpIsNaN,
            out var cmpStatus)) {
      return cmpStatus;
    }

    if (cmpIsNaN && isOrdered) {
      return NullIfValidationStatus.ORDERED_COMPARE_UNSUPPORTED;
    }

    if (!TryFormatFloatingLiteral_(
            attr.Sentinel!,
            primitiveType,
            out var sentLit,
            out _,
            out var sentStatus)) {
      return sentStatus;
    }

    model = new NullIfModel(
        attr.CompareOp,
        cmpLit,
        sentLit,
        CompareIsNaN: cmpIsNaN);
    return NullIfValidationStatus.OK;
  }

  private static NullIfValidationStatus TryBindBool_(
      IPrimitiveMemberType primType,
      NullIfAttribute attr,
      bool isOrdered,
      out NullIfModel? model) {
    model = null;
    var wireNumberType = primType.UseAltFormat
        ? primType.AltFormat
        : NumberType.Byte;
    var wireCSharpType = SchemaGeneratorUtil.GetTypeName(wireNumberType);

    if (attr.CompareValue is bool cmpBool) {
      if (isOrdered) {
        return NullIfValidationStatus.ORDERED_COMPARE_UNSUPPORTED;
      }

      if (attr.Sentinel is not bool sentBool) {
        return NullIfValidationStatus.INVALID_VALUE;
      }

      model = new NullIfModel(
          attr.CompareOp,
          cmpBool ? "true" : "false",
          $"(({wireCSharpType}) {(sentBool ? 1 : 0)})",
          IsBoolSentinel: true);
      return NullIfValidationStatus.OK;
    }

    var wireIntType = CreateWireIntegerMemberType_(wireNumberType);
    if (!UntilHelper.TryFormatSentinelLiteral(
            attr.CompareValue,
            wireIntType,
            out var cmpLit,
            out var cmpStatus)) {
      return MapSentinelStatus_(cmpStatus);
    }

    if (!UntilHelper.TryFormatSentinelLiteral(
            attr.Sentinel,
            wireIntType,
            out var sentLit,
            out var sentStatus)) {
      return MapSentinelStatus_(sentStatus);
    }

    model = new NullIfModel(attr.CompareOp, cmpLit!, sentLit!);
    return NullIfValidationStatus.OK;
  }

  private static NullIfValidationStatus TryBindEnum_(
      IBetterSymbol memberSymbol,
      ITypeInfo memberTypeInfo,
      IPrimitiveMemberType primType,
      NullIfAttribute attr,
      out NullIfModel? model) {
    model = null;
    var attrData = memberSymbol.Symbol.GetAttributes()
                               .FirstOrDefault(a => a.AttributeClass?.IsAttribute<NullIfAttribute>() == true);
    if (attrData != null) {
      var cmpArgIndex = attrData.ConstructorArguments.Length >= 2 ? 1 : 0;
      if (!IfConditionUtil.HasCompatibleEnumConstant(
              memberSymbol,
              nameof(NullIfAttribute),
              cmpArgIndex,
              memberTypeInfo,
              attrData)) {
        return NullIfValidationStatus.INCOMPATIBLE_ENUM_TYPE;
      }

      foreach (var named in attrData.NamedArguments) {
        if (named.Key == nameof(NullIfAttribute.Sentinel) &&
            named.Value.Kind == TypedConstantKind.Enum &&
            named.Value.Type != null &&
            !SymbolEqualityComparer.Default.Equals(
                named.Value.Type,
                memberTypeInfo.TypeSymbol.AsNonNullable())) {
          return NullIfValidationStatus.INCOMPATIBLE_ENUM_TYPE;
        }
      }
    }

    var wireNumberType = primType.UseAltFormat
        ? primType.AltFormat
        : HasValueFlagUtil.ResolveFlagComputePrimitive_((IIntegerMemberType) primType).AsNumberType();
    var wireIntType = CreateWireIntegerMemberType_(wireNumberType);

    if (!UntilHelper.TryFormatSentinelLiteral(
            attr.CompareValue,
            wireIntType,
            out var cmpLit,
            out var cmpStatus)) {
      return MapSentinelStatus_(cmpStatus);
    }

    if (!UntilHelper.TryFormatSentinelLiteral(
            attr.Sentinel,
            wireIntType,
            out var sentLit,
            out var sentStatus)) {
      return MapSentinelStatus_(sentStatus);
    }

    model = new NullIfModel(attr.CompareOp, cmpLit!, sentLit!);
    return NullIfValidationStatus.OK;
  }

  private static NullIfValidationStatus TryBindScalarIntOrChar_(
      IPrimitiveMemberType primType,
      NullIfAttribute attr,
      out NullIfModel? model) {
    model = null;
    var formatTarget = primType.UseAltFormat && primType.PrimitiveType != SchemaPrimitiveType.Char
        ? CreateWireIntegerMemberType_(primType.AltFormat, primType.PrimitiveType == SchemaPrimitiveType.Char)
        : primType;

    if (!UntilHelper.TryFormatSentinelLiteral(
            attr.CompareValue,
            formatTarget,
            out var cmpLit,
            out var cmpStatus)) {
      return MapSentinelStatus_(cmpStatus);
    }

    if (!UntilHelper.TryFormatSentinelLiteral(
            attr.Sentinel,
            formatTarget,
            out var sentLit,
            out var sentStatus)) {
      return MapSentinelStatus_(sentStatus);
    }

    model = new NullIfModel(attr.CompareOp, cmpLit!, sentLit!);
    return NullIfValidationStatus.OK;
  }

  private static IntegerMemberType CreateWireIntegerMemberType_(
      NumberType wireNumberType,
      bool isChar = false) {
    var prim = isChar
        ? SchemaPrimitiveType.Char
        : wireNumberType switch {
            NumberType.Int24  => SchemaPrimitiveType.Int32,
            NumberType.UInt24 => SchemaPrimitiveType.UInt32,
            _                 => wireNumberType.AsPrimitiveType(),
        };
    var useAlt = prim != wireNumberType.AsPrimitiveType() || isChar;
    return new IntegerMemberType(
        PrimitiveType: prim,
        IsReadOnly: false,
        IsNullable: false,
        UseAltFormat: useAlt,
        AltFormat: useAlt ? wireNumberType : default,
        EnumQualifiedName: "",
        SizeOfStream: false,
        LengthOfStringMembers: EquatableArray<IMemberReference>.Empty,
        LengthOfSequenceMembers: EquatableArray<IMemberReference>.Empty,
        AccessChainToSizeOf: null,
        PointerToAttribute: null);
  }

  private static bool TryFormatFloatingLiteral_(
      object value,
      SchemaPrimitiveType primitiveType,
      out string literal,
      out bool isNaN,
      out NullIfValidationStatus status) {
    literal = "";
    isNaN = false;

    if (primitiveType == SchemaPrimitiveType.Decimal) {
      if (value is not (sbyte or byte or short or ushort or int or uint or long
          or ulong or float or double or decimal)) {
        status = NullIfValidationStatus.INVALID_VALUE;
        return false;
      }

      try {
        var dec = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        literal = $"{dec.ToString(CultureInfo.InvariantCulture)}m";
        status = NullIfValidationStatus.OK;
        return true;
      } catch (OverflowException) {
        status = NullIfValidationStatus.VALUE_OUT_OF_RANGE;
        return false;
      }
    }

    if (value is not (sbyte or byte or short or ushort or int or uint or long
        or ulong or float or double)) {
      status = NullIfValidationStatus.INVALID_VALUE;
      return false;
    }

    var d = Convert.ToDouble(value, CultureInfo.InvariantCulture);
    if (primitiveType == SchemaPrimitiveType.Double) {
      if (double.IsNaN(d)) {
        isNaN = true;
        literal = "double.NaN";
      } else if (double.IsPositiveInfinity(d)) {
        literal = "double.PositiveInfinity";
      } else if (double.IsNegativeInfinity(d)) {
        literal = "double.NegativeInfinity";
      } else {
        literal = $"{d.ToString("R", CultureInfo.InvariantCulture)}d";
      }
      status = NullIfValidationStatus.OK;
      return true;
    }

    var f = (float) d;
    if (!double.IsNaN(d) && !double.IsInfinity(d) && float.IsInfinity(f)) {
      status = NullIfValidationStatus.VALUE_OUT_OF_RANGE;
      return false;
    }

    string floatLit;
    if (float.IsNaN(f)) {
      isNaN = true;
      floatLit = primitiveType == SchemaPrimitiveType.SystemHalf
          ? "System.Half.NaN"
          : "float.NaN";
    } else if (float.IsPositiveInfinity(f)) {
      floatLit = primitiveType == SchemaPrimitiveType.SystemHalf
          ? "System.Half.PositiveInfinity"
          : "float.PositiveInfinity";
    } else if (float.IsNegativeInfinity(f)) {
      floatLit = primitiveType == SchemaPrimitiveType.SystemHalf
          ? "System.Half.NegativeInfinity"
          : "float.NegativeInfinity";
    } else {
      var rawFloat = $"{f.ToString("R", CultureInfo.InvariantCulture)}f";
      floatLit = primitiveType == SchemaPrimitiveType.SystemHalf
          ? $"((System.Half) {rawFloat})"
          : rawFloat;
    }

    literal = floatLit;
    status = NullIfValidationStatus.OK;
    return true;
  }

  private static NullIfValidationStatus MapSentinelStatus_(
      UntilHelper.SentinelParseStatus status)
    => status switch {
        UntilHelper.SentinelParseStatus.OUT_OF_RANGE => NullIfValidationStatus.VALUE_OUT_OF_RANGE,
        UntilHelper.SentinelParseStatus.UNSUPPORTED_ELEMENT_TYPE => NullIfValidationStatus.UNSUPPORTED_TARGET_TYPE,
        _ => NullIfValidationStatus.INVALID_VALUE,
    };
}
