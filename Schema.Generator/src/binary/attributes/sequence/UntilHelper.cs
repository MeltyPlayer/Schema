using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using schema.binary.parser;
using schema.binary.text;
using schema.util.symbols;

namespace schema.binary.attributes;

public static class UntilHelper {
  public enum SentinelParseStatus {
    OK,
    UNSUPPORTED_ELEMENT_TYPE,
    INVALID_VALUE,
    OUT_OF_RANGE,
  }

  public enum PredicateResolveStatus {
    OK,
    NOT_FOUND,
    NOT_A_METHOD,
    WRONG_SIGNATURE,
    WRONG_RETURN_TYPE,
  }

  public enum TerminatorResolveStatus {
    OK,
    NOT_FOUND,
    UNSUPPORTED_MEMBER_KIND,
    METHOD_HAS_PARAMETERS,
    WRONG_TYPE,
  }

  public static UntilModel ParseUntilPredicateModel(
      UntilPredicateAttribute untilPredicateAttribute,
      INamedTypeSymbol containerTypeSymbol,
      ITypeSymbol elementTypeSymbol) {
    var predicateName = untilPredicateAttribute.PredicateName ?? "";
    TryResolvePredicate(
        containerTypeSymbol,
        elementTypeSymbol,
        predicateName,
        out var isPredicateStatic,
        out var isPredicateByIn,
        out _);

    var hasTerminator = !string.IsNullOrEmpty(untilPredicateAttribute.Terminator);
    var terminatorName = hasTerminator ? untilPredicateAttribute.Terminator : null;
    var isTerminatorStatic = false;
    var isTerminatorMethod = false;
    if (terminatorName != null) {
      TryResolveTerminator(
          containerTypeSymbol,
          elementTypeSymbol,
          terminatorName,
          out isTerminatorStatic,
          out isTerminatorMethod,
          out _);
    }

    return new UntilModel(
        IsPredicate: true,
        PredicateName: predicateName,
        IsPredicateStatic: isPredicateStatic,
        IsPredicateByIn: isPredicateByIn,
        SentinelLiteral: null,
        IncludeTerminator: untilPredicateAttribute.IncludeTerminator,
        TerminatorName: terminatorName,
        IsTerminatorStatic: isTerminatorStatic,
        IsTerminatorMethod: isTerminatorMethod);
  }

  public static UntilModel ParseUntilSentinelModel(
      UntilSentinelAttribute untilSentinelAttribute,
      IMemberType elementMemberType) {
    TryFormatSentinelLiteral(
        untilSentinelAttribute.SentinelValue,
        elementMemberType,
        out var sentinelLiteral,
        out _);

    return new UntilModel(
        IsPredicate: false,
        PredicateName: null,
        IsPredicateStatic: false,
        IsPredicateByIn: false,
        SentinelLiteral: sentinelLiteral,
        IncludeTerminator: untilSentinelAttribute.IncludeTerminator,
        TerminatorName: null,
        IsTerminatorStatic: false,
        IsTerminatorMethod: false);
  }

  public static bool TryResolvePredicate(
      INamedTypeSymbol containerTypeSymbol,
      ITypeSymbol elementTypeSymbol,
      string predicateName,
      out bool isStatic,
      out bool passByIn,
      out PredicateResolveStatus status) {
    isStatic = false;
    passByIn = false;

    if (string.IsNullOrEmpty(predicateName)) {
      status = PredicateResolveStatus.NOT_FOUND;
      return false;
    }

    var candidates =
        GetAccessibleMembers_(containerTypeSymbol, predicateName).ToArray();
    if (candidates.Length == 0) {
      status = PredicateResolveStatus.NOT_FOUND;
      return false;
    }

    var methods = candidates.OfType<IMethodSymbol>().ToArray();
    if (methods.Length == 0) {
      status = PredicateResolveStatus.NOT_A_METHOD;
      return false;
    }

    var hasMatchingSignature = false;
    foreach (var method in methods) {
      if (method.Parameters.Length != 1) {
        continue;
      }

      var param = method.Parameters[0];
      if (param.RefKind is not (RefKind.None or RefKind.In)) {
        continue;
      }

      if (!IsTypeAssignableTo_(elementTypeSymbol, param.Type)) {
        continue;
      }

      hasMatchingSignature = true;
      if (method.ReturnType.SpecialType == SpecialType.System_Boolean) {
        isStatic = method.IsStatic;
        passByIn = param.RefKind == RefKind.In;
        status = PredicateResolveStatus.OK;
        return true;
      }
    }

    status = hasMatchingSignature
        ? PredicateResolveStatus.WRONG_RETURN_TYPE
        : PredicateResolveStatus.WRONG_SIGNATURE;
    return false;
  }

  public static bool TryResolveTerminator(
      INamedTypeSymbol containerTypeSymbol,
      ITypeSymbol elementTypeSymbol,
      string terminatorName,
      out bool isStatic,
      out bool isMethod,
      out TerminatorResolveStatus status) {
    isStatic = false;
    isMethod = false;

    if (string.IsNullOrEmpty(terminatorName)) {
      status = TerminatorResolveStatus.NOT_FOUND;
      return false;
    }

    var candidates =
        GetAccessibleMembers_(containerTypeSymbol, terminatorName).ToArray();
    if (candidates.Length == 0) {
      status = TerminatorResolveStatus.NOT_FOUND;
      return false;
    }

    foreach (var candidate in candidates) {
      switch (candidate) {
        case IFieldSymbol field: {
          if (IsTypeAssignableTo_(field.Type, elementTypeSymbol)) {
            isStatic = field.IsStatic;
            isMethod = false;
            status = TerminatorResolveStatus.OK;
            return true;
          }
          status = TerminatorResolveStatus.WRONG_TYPE;
          return false;
        }
        case IPropertySymbol prop when prop.GetMethod != null: {
          if (IsTypeAssignableTo_(prop.Type, elementTypeSymbol)) {
            isStatic = prop.IsStatic;
            isMethod = false;
            status = TerminatorResolveStatus.OK;
            return true;
          }
          status = TerminatorResolveStatus.WRONG_TYPE;
          return false;
        }
      }
    }

    var methods = candidates.OfType<IMethodSymbol>().ToArray();
    if (methods.Length > 0) {
      var hasZeroArg = false;
      foreach (var method in methods) {
        if (method.Parameters.Length != 0) {
          continue;
        }

        hasZeroArg = true;
        if (!method.ReturnsVoid &&
            IsTypeAssignableTo_(method.ReturnType, elementTypeSymbol)) {
          isStatic = method.IsStatic;
          isMethod = true;
          status = TerminatorResolveStatus.OK;
          return true;
        }
      }

      status = hasZeroArg
          ? TerminatorResolveStatus.WRONG_TYPE
          : TerminatorResolveStatus.METHOD_HAS_PARAMETERS;
      return false;
    }

    status = TerminatorResolveStatus.UNSUPPORTED_MEMBER_KIND;
    return false;
  }

  public static bool TryFormatSentinelLiteral(
      object? sentinelValue,
      IMemberType elementType,
      out string? literal,
      out SentinelParseStatus status) {
    literal = null;
    if (elementType is IStringType) {
      if (sentinelValue is string strVal) {
        literal = SymbolDisplay.FormatLiteral(strVal, true);
        status = SentinelParseStatus.OK;
        return true;
      }

      status = SentinelParseStatus.INVALID_VALUE;
      return false;
    }

    if (sentinelValue == null ||
        elementType is not IPrimitiveMemberType primitive) {
      status = elementType is IPrimitiveMemberType
          ? SentinelParseStatus.INVALID_VALUE
          : SentinelParseStatus.UNSUPPORTED_ELEMENT_TYPE;
      return false;
    }

    if (primitive is IIntegerMemberType {
            EnumQualifiedName: { Length: > 0 } enumQualifiedName
        }) {
      var underlyingType = primitive.UseAltFormat
          ? primitive.AltFormat
          : primitive.PrimitiveType.AsNumberType();
      if (!TryValidateAndFormatInteger_(
              sentinelValue,
              underlyingType,
              underlyingType,
              out var rawLiteral,
              out status)) {
        return false;
      }

      literal = $"(({enumQualifiedName}){rawLiteral})";
      return true;
    }

    switch (primitive.PrimitiveType) {
      case SchemaPrimitiveType.Boolean: {
        if (sentinelValue is bool b) {
          literal = b ? "true" : "false";
          status = SentinelParseStatus.OK;
          return true;
        }
        status = SentinelParseStatus.INVALID_VALUE;
        return false;
      }
      case SchemaPrimitiveType.Char: {
        if (sentinelValue is char ch) {
          literal = SymbolDisplay.FormatLiteral(ch, true);
          status = SentinelParseStatus.OK;
          return true;
        }
        status = SentinelParseStatus.INVALID_VALUE;
        return false;
      }
      case SchemaPrimitiveType.Single:
      case SchemaPrimitiveType.Double: {
        return TryFormatFloat_(
            sentinelValue,
            primitive.PrimitiveType == SchemaPrimitiveType.Double,
            out literal,
            out status);
      }
    }

    if (primitive is IIntegerMemberType) {
      var csharpNumberType = primitive.PrimitiveType.AsNumberType();
      var storageNumberType = primitive.UseAltFormat
          ? primitive.AltFormat
          : csharpNumberType;
      if (!TryValidateAndFormatInteger_(
              sentinelValue,
              csharpNumberType,
              storageNumberType,
              out var rawLiteral,
              out status)) {
        return false;
      }

      var csharpTypeName = SchemaGeneratorUtil.GetTypeName(csharpNumberType);
      literal = $"(({csharpTypeName}){rawLiteral})";
      return true;
    }

    status = SentinelParseStatus.UNSUPPORTED_ELEMENT_TYPE;
    return false;
  }

  private static bool TryFormatFloat_(
      object value,
      bool isDouble,
      out string? literal,
      out SentinelParseStatus status) {
    literal = null;
    if (value is not (sbyte or byte or short or ushort or int or uint or long
        or ulong or float or double)) {
      status = SentinelParseStatus.INVALID_VALUE;
      return false;
    }

    if (isDouble) {
      var d = Convert.ToDouble(value, CultureInfo.InvariantCulture);
      if (double.IsNaN(d)) {
        literal = "double.NaN";
      } else if (double.IsPositiveInfinity(d)) {
        literal = "double.PositiveInfinity";
      } else if (double.IsNegativeInfinity(d)) {
        literal = "double.NegativeInfinity";
      } else {
        literal = $"{d.ToString("R", CultureInfo.InvariantCulture)}d";
      }
      status = SentinelParseStatus.OK;
      return true;
    }

    var dForFloat = Convert.ToDouble(value, CultureInfo.InvariantCulture);
    var f = (float) dForFloat;
    if (!double.IsNaN(dForFloat) &&
        !double.IsInfinity(dForFloat) &&
        float.IsInfinity(f)) {
      status = SentinelParseStatus.OUT_OF_RANGE;
      return false;
    }

    if (float.IsNaN(f)) {
      literal = "float.NaN";
    } else if (float.IsPositiveInfinity(f)) {
      literal = "float.PositiveInfinity";
    } else if (float.IsNegativeInfinity(f)) {
      literal = "float.NegativeInfinity";
    } else {
      literal = $"{f.ToString("R", CultureInfo.InvariantCulture)}f";
    }
    status = SentinelParseStatus.OK;
    return true;
  }

  private static bool TryValidateAndFormatInteger_(
      object value,
      NumberType csharpNumberType,
      NumberType storageNumberType,
      out string literal,
      out SentinelParseStatus status) {
    literal = "";
    bool isUnsignedInput;
    ulong uVal = 0;
    long sVal = 0;

    switch (value) {
      case sbyte v:
        isUnsignedInput = false;
        sVal = v;
        break;
      case short v:
        isUnsignedInput = false;
        sVal = v;
        break;
      case int v:
        isUnsignedInput = false;
        sVal = v;
        break;
      case long v:
        isUnsignedInput = false;
        sVal = v;
        break;
      case byte v:
        isUnsignedInput = true;
        uVal = v;
        break;
      case ushort v:
        isUnsignedInput = true;
        uVal = v;
        break;
      case uint v:
        isUnsignedInput = true;
        uVal = v;
        break;
      case ulong v:
        isUnsignedInput = true;
        uVal = v;
        break;
      default:
        status = SentinelParseStatus.INVALID_VALUE;
        return false;
    }

    if (!IsInRange_(isUnsignedInput, sVal, uVal, csharpNumberType) ||
        !IsInRange_(isUnsignedInput, sVal, uVal, storageNumberType)) {
      status = SentinelParseStatus.OUT_OF_RANGE;
      return false;
    }

    literal = FormatInteger_(isUnsignedInput, sVal, uVal, csharpNumberType);
    status = SentinelParseStatus.OK;
    return true;
  }

  private static bool IsInRange_(
      bool isUnsignedInput,
      long sVal,
      ulong uVal,
      NumberType numberType) {
    if (isUnsignedInput) {
      return numberType switch {
          NumberType.SByte  => uVal <= (ulong) sbyte.MaxValue,
          NumberType.Byte   => uVal <= byte.MaxValue,
          NumberType.Int16  => uVal <= (ulong) short.MaxValue,
          NumberType.UInt16 => uVal <= ushort.MaxValue,
          NumberType.Int24  => uVal <= 8388607UL,
          NumberType.UInt24 => uVal <= 16777215UL,
          NumberType.Int32  => uVal <= int.MaxValue,
          NumberType.UInt32 => uVal <= uint.MaxValue,
          NumberType.Int64   => uVal <= long.MaxValue,
          NumberType.UInt64  => true,
          NumberType.ULeb128  => true,
          NumberType.SLeb128  => uVal <= long.MaxValue,
          NumberType.Vlq      => true,
          NumberType.ZigZag32 => uVal <= int.MaxValue,
          NumberType.ZigZag64 => uVal <= long.MaxValue,
          _                        => false,
      };
    }

    return numberType switch {
        NumberType.SByte   => sVal is >= sbyte.MinValue and <= sbyte.MaxValue,
        NumberType.Byte    => sVal is >= byte.MinValue and <= byte.MaxValue,
        NumberType.Int16   => sVal is >= short.MinValue and <= short.MaxValue,
        NumberType.UInt16  => sVal is >= ushort.MinValue and <= ushort.MaxValue,
        NumberType.Int24   => sVal is >= -8388608L and <= 8388607L,
        NumberType.UInt24  => sVal is >= 0L and <= 16777215L,
        NumberType.Int32   => sVal is >= int.MinValue and <= int.MaxValue,
        NumberType.UInt32  => sVal is >= 0L and <= uint.MaxValue,
        NumberType.Int64   => true,
        NumberType.UInt64  => sVal >= 0,
        NumberType.ULeb128  => sVal >= 0,
        NumberType.SLeb128  => true,
        NumberType.Vlq      => sVal >= 0,
        NumberType.ZigZag32 => sVal is >= int.MinValue and <= int.MaxValue,
        NumberType.ZigZag64 => true,
        _                        => false,
    };
  }

  private static string FormatInteger_(
      bool isUnsignedInput,
      long sVal,
      ulong uVal,
      NumberType csharpNumberType) {
    if (csharpNumberType == NumberType.UInt64) {
      var v = isUnsignedInput ? uVal : (ulong) sVal;
      return $"{v.ToString(CultureInfo.InvariantCulture)}UL";
    }

    if (csharpNumberType == NumberType.Int64) {
      var v = isUnsignedInput ? (long) uVal : sVal;
      return v == long.MinValue
          ? "unchecked((long)0x8000000000000000UL)"
          : $"{v.ToString(CultureInfo.InvariantCulture)}L";
    }

    if (csharpNumberType is NumberType.UInt32 or NumberType.UInt24) {
      var v = isUnsignedInput ? (uint) uVal : (uint) sVal;
      return $"{v.ToString(CultureInfo.InvariantCulture)}U";
    }

    var signed = isUnsignedInput ? (long) uVal : sVal;
    if (csharpNumberType == NumberType.Int32 && signed == int.MinValue) {
      return "int.MinValue";
    }

    return signed < 0
        ? $"({signed.ToString(CultureInfo.InvariantCulture)})"
        : signed.ToString(CultureInfo.InvariantCulture);
  }

  private static IEnumerable<ISymbol> GetAccessibleMembers_(
      INamedTypeSymbol containerTypeSymbol,
      string name) {
    for (INamedTypeSymbol? cur = containerTypeSymbol;
         cur != null;
         cur = cur.BaseType) {
      foreach (var member in cur.GetMembers(name)) {
        if (SymbolEqualityComparer.Default.Equals(cur, containerTypeSymbol) ||
            member.DeclaredAccessibility != Accessibility.Private) {
          yield return member;
        }
      }
    }
  }

  private static bool IsTypeAssignableTo_(
      ITypeSymbol source,
      ITypeSymbol target) {
    var src = UnwrapTupleUnderlying_(source.AsNonNullable());
    var dst = UnwrapTupleUnderlying_(target.AsNonNullable());
    if (SymbolEqualityComparer.Default.Equals(src, dst)) {
      return true;
    }

    return source.AsNonNullable().Implements(target.AsNonNullable());
  }

  private static ITypeSymbol UnwrapTupleUnderlying_(ITypeSymbol type)
    => type is INamedTypeSymbol { TupleUnderlyingType: { } underlying }
        ? underlying
        : type;
}
