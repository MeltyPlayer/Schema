using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

/// <summary>Helpers for union case write ordering, type assignability, tag validation, and formatting.</summary>
internal static class UnionTagHelper {
  public static UnionCaseModel[] ComputeWriteOrders(
      IReadOnlyList<(ITypeSymbol? Type, UnionCaseModel Model)> parsedCases) {
    var count = parsedCases.Count;
    var writeOrders = new int[count];
    var placed = new bool[count];
    var nextOrder = 0;

    while (nextOrder < count) {
      var chosenIndex = -1;
      for (var i = 0; i < count; ++i) {
        if (placed[i]) {
          continue;
        }

        var candidateType = parsedCases[i].Type;
        if (candidateType == null) {
          chosenIndex = i;
          break;
        }

        // Choose the first unplaced case that has no unplaced derived subtype.
        var hasDerived = false;
        for (var j = 0; j < count; ++j) {
          if (i == j || placed[j]) {
            continue;
          }

          var otherType = parsedCases[j].Type;
          if (otherType != null &&
              !SymbolEqualityComparer.Default.Equals(otherType, candidateType) &&
              IsAssignableTo(otherType, candidateType)) {
            hasDerived = true;
            break;
          }
        }

        if (!hasDerived) {
          chosenIndex = i;
          break;
        }
      }

      if (chosenIndex == -1) {
        for (var i = 0; i < count; ++i) {
          if (!placed[i]) {
            chosenIndex = i;
            break;
          }
        }
      }

      placed[chosenIndex] = true;
      writeOrders[chosenIndex] = nextOrder++;
    }

    var result = new UnionCaseModel[count];
    for (var i = 0; i < count; ++i) {
      result[i] = parsedCases[i].Model with { WriteOrderIndex = writeOrders[i] };
    }
    return result;
  }

  public static bool IsAssignableTo(
      ITypeSymbol sourceType,
      ITypeSymbol targetType) {
    if (targetType.SpecialType == SpecialType.System_Object) {
      return true;
    }

    if (SymbolEqualityComparer.Default.Equals(sourceType, targetType)) {
      return true;
    }

    if (sourceType.AllInterfaces.Any(
            i => SymbolEqualityComparer.Default.Equals(i, targetType))) {
      return true;
    }

    return sourceType.GetBaseTypes().Any(
        b => SymbolEqualityComparer.Default.Equals(b, targetType));
  }

  public static UnionTagValidationStatus ValidateTagConstant(
      TypedConstant tagConstant,
      ITypeSymbol? tagTypeSymbol,
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      bool isTagNullable = false) {
    if (tagConstant.IsNull || tagConstant.Value == null) {
      return isTagNullable
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.NULL_ON_NON_NULLABLE;
    }

    var unwrappedTagType = tagTypeSymbol?.AsNonNullable();
    var valueType = tagConstant.Type?.AsNonNullable();
    if (valueType == null) {
      return UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (tagKind == SwitchTagKind.ENUM && unwrappedTagType != null) {
      return SymbolEqualityComparer.Default.Equals(valueType, unwrappedTagType)
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (valueType.TypeKind == TypeKind.Enum) {
      return UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (tagKind == SwitchTagKind.STRING) {
      return tagConstant.Value is string
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (unwrappedTagType != null) {
      switch (unwrappedTagType.SpecialType) {
        case SpecialType.System_Boolean:
          return tagConstant.Value is bool
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
        case SpecialType.System_Char:
          return tagConstant.Value is char
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
        case SpecialType.System_String:
          return tagConstant.Value is string
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
        case SpecialType.System_Single:
          return tagConstant.Value is float
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
        case SpecialType.System_Double:
          return tagConstant.Value is double
              ? UnionTagValidationStatus.VALID
              : UnionTagValidationStatus.TYPE_MISMATCH;
      }
    }

    if (unwrappedTagType == null &&
        tagIntType is IntegerType.Int24 or IntegerType.UInt24) {
      if (valueType.SpecialType is not (SpecialType.System_SByte
                                     or SpecialType.System_Byte
                                     or SpecialType.System_Int16
                                     or SpecialType.System_UInt16
                                     or SpecialType.System_Int32
                                     or SpecialType.System_UInt32
                                     or SpecialType.System_Int64
                                     or SpecialType.System_UInt64)) {
        return UnionTagValidationStatus.TYPE_MISMATCH;
      }

      if (tagConstant.Value is ulong ul24) {
        var fits = tagIntType == IntegerType.Int24
            ? ul24 <= 8388607
            : ul24 <= 16777215;
        return fits ? UnionTagValidationStatus.VALID : UnionTagValidationStatus.OUT_OF_RANGE;
      }

      var signed24 = Convert.ToInt64(tagConstant.Value, CultureInfo.InvariantCulture);
      var fits24 = tagIntType == IntegerType.Int24
          ? signed24 is >= -8388608 and <= 8388607
          : signed24 is >= 0 and <= 16777215;
      return fits24 ? UnionTagValidationStatus.VALID : UnionTagValidationStatus.OUT_OF_RANGE;
    }

    var targetSpecialType =
        unwrappedTagType?.SpecialType is { } sp && sp != SpecialType.None
            ? sp
            : tagIntType.AsPrimitiveType().GetUnderlyingPrimitiveType() switch {
                SchemaPrimitiveType.SByte  => SpecialType.System_SByte,
                SchemaPrimitiveType.Byte   => SpecialType.System_Byte,
                SchemaPrimitiveType.Int16  => SpecialType.System_Int16,
                SchemaPrimitiveType.UInt16 => SpecialType.System_UInt16,
                SchemaPrimitiveType.Int32  => SpecialType.System_Int32,
                SchemaPrimitiveType.UInt32 => SpecialType.System_UInt32,
                SchemaPrimitiveType.Int64  => SpecialType.System_Int64,
                SchemaPrimitiveType.UInt64 => SpecialType.System_UInt64,
                _                          => SpecialType.None,
            };

    if (targetSpecialType is SpecialType.System_SByte
                          or SpecialType.System_Byte
                          or SpecialType.System_Int16
                          or SpecialType.System_UInt16
                          or SpecialType.System_Int32
                          or SpecialType.System_UInt32
                          or SpecialType.System_Int64
                          or SpecialType.System_UInt64) {
      if (valueType.SpecialType == targetSpecialType) {
        return UnionTagValidationStatus.VALID;
      }

      if (valueType.SpecialType is not (SpecialType.System_SByte
                                     or SpecialType.System_Byte
                                     or SpecialType.System_Int16
                                     or SpecialType.System_UInt16
                                     or SpecialType.System_Int32
                                     or SpecialType.System_UInt32
                                     or SpecialType.System_Int64
                                     or SpecialType.System_UInt64)) {
        return UnionTagValidationStatus.TYPE_MISMATCH;
      }

      return FitsInTargetIntegerRange_(
          tagConstant.Value,
          targetSpecialType)
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.OUT_OF_RANGE;
    }

    return UnionTagValidationStatus.TYPE_MISMATCH;
  }

  private static bool FitsInTargetIntegerRange_(
      object value,
      SpecialType targetSpecialType) {
    if (value is ulong ul) {
      return targetSpecialType switch {
          SpecialType.System_SByte  => ul <= (ulong) sbyte.MaxValue,
          SpecialType.System_Byte   => ul <= byte.MaxValue,
          SpecialType.System_Int16  => ul <= (ulong) short.MaxValue,
          SpecialType.System_UInt16 => ul <= ushort.MaxValue,
          SpecialType.System_Int32  => ul <= int.MaxValue,
          SpecialType.System_UInt32 => ul <= uint.MaxValue,
          SpecialType.System_Int64  => ul <= long.MaxValue,
          SpecialType.System_UInt64 => true,
          _ => false,
      };
    }

    var signedVal = Convert.ToInt64(value, CultureInfo.InvariantCulture);
    return targetSpecialType switch {
        SpecialType.System_SByte  => signedVal is >= sbyte.MinValue and <= sbyte.MaxValue,
        SpecialType.System_Byte   => signedVal is >= byte.MinValue and <= byte.MaxValue,
        SpecialType.System_Int16  => signedVal is >= short.MinValue and <= short.MaxValue,
        SpecialType.System_UInt16 => signedVal is >= ushort.MinValue and <= ushort.MaxValue,
        SpecialType.System_Int32  => signedVal is >= int.MinValue and <= int.MaxValue,
        SpecialType.System_UInt32 => signedVal is >= uint.MinValue and <= uint.MaxValue,
        SpecialType.System_Int64  => true,
        SpecialType.System_UInt64 => signedVal >= 0,
        _ => false,
    };
  }

  public static string FormatTagLiteral(
      TypedConstant tagConstant,
      ITypeSymbol? tagTypeSymbol,
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      INamedTypeSymbol containerTypeSymbol) {
    if (tagConstant.IsNull || tagConstant.Value == null) {
      return "null";
    }

    var unwrappedTagType = tagTypeSymbol?.AsNonNullable();
    if (tagKind == SwitchTagKind.ENUM && unwrappedTagType != null) {
      var enumQualifiedName =
          containerTypeSymbol.GetQualifiedNameFromCurrentSymbol(unwrappedTagType);
      var numericText = tagConstant.Value is IFormattable formattable
          ? formattable.ToString(null, CultureInfo.InvariantCulture)
          : tagConstant.Value.ToString() ?? "0";
      return numericText.StartsWith("-", StringComparison.Ordinal)
          ? $"({enumQualifiedName}) ({numericText})"
          : $"({enumQualifiedName}) {numericText}";
    }

    return tagConstant.Value switch {
        string strVal => SymbolDisplay.FormatLiteral(strVal, quote: true),
        char chVal => SymbolDisplay.FormatLiteral(chVal, quote: true),
        bool boolVal => boolVal ? "true" : "false",
        _ => FormatNumericTagLiteral(
            tagConstant.Value,
            tagIntType != IntegerType.Undefined
                ? tagIntType.AsPrimitiveType().GetUnderlyingPrimitiveType()
                : tagTypeSymbol?.AsNonNullable().IsPrimitive(out var sp) == true
                    ? sp
                    : SchemaPrimitiveType.Undefined),
    };
  }

  public static string FormatNumericTagLiteral(
      object value,
      SchemaPrimitiveType primitiveType) {
    var text = value is IFormattable formattable
        ? formattable.ToString(null, CultureInfo.InvariantCulture)
        : value.ToString() ?? "0";
    var wrappedText = text.StartsWith("-", StringComparison.Ordinal)
        ? $"({text})"
        : text;

    return primitiveType switch {
        SchemaPrimitiveType.SByte  => $"(sbyte) {wrappedText}",
        SchemaPrimitiveType.Byte   => $"(byte) {wrappedText}",
        SchemaPrimitiveType.Int16  => $"(short) {wrappedText}",
        SchemaPrimitiveType.UInt16 => $"(ushort) {wrappedText}",
        SchemaPrimitiveType.Int32  => text,
        SchemaPrimitiveType.UInt32 => $"(uint) {wrappedText}",
        SchemaPrimitiveType.Int64  => $"(long) {wrappedText}",
        SchemaPrimitiveType.UInt64 => $"(ulong) {wrappedText}",
        SchemaPrimitiveType.Single => value is float f
            ? $"{f.ToString("R", CultureInfo.InvariantCulture)}f"
            : $"(float) {wrappedText}",
        SchemaPrimitiveType.Double => value is double d
            ? d.ToString("R", CultureInfo.InvariantCulture)
            : $"(double) {wrappedText}",
        _ => text,
    };
  }
}
