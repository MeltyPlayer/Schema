using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.attributes;

internal readonly record struct NumericTagInterval(
    bool IsRange,
    bool IsUnsigned,
    ulong UStart,
    ulong UEnd,
    long SStart,
    long SEnd);

/// <summary>Analyzes union tag point intervals, range overlaps, and closed-domain exhaustiveness.</summary>
internal static class UnionIntervalAnalyzer {
  public static bool TryBuildPointInterval(
      object? value,
      ITypeSymbol? tagTypeSymbol,
      SwitchTagKind tagKind,
      IntegerType effectiveTagIntType,
      out NumericTagInterval interval) {
    interval = default;
    if (value == null || tagKind == SwitchTagKind.STRING) {
      return false;
    }

    if (value is char ch) {
      interval = new NumericTagInterval(false, false, ch, ch, ch, ch);
      return true;
    }

    if (value is bool or float or double) {
      return false;
    }

    var isUnsigned = effectiveTagIntType == IntegerType.UInt64 ||
                     tagTypeSymbol?.AsNonNullable().SpecialType == SpecialType.System_UInt64;
    if (isUnsigned) {
      try {
        var u = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
        interval = new NumericTagInterval(false, true, u, u, 0, 0);
        return true;
      } catch {
        return false;
      }
    }

    try {
      var s = Convert.ToInt64(value, CultureInfo.InvariantCulture);
      interval = new NumericTagInterval(false, false, 0, 0, s, s);
      return true;
    } catch {
      return false;
    }
  }

  public static bool DetectOverlappingRanges(
      IReadOnlyList<NumericTagInterval> pointIntervals,
      IReadOnlyList<NumericTagInterval> rangeIntervals) {
    if (rangeIntervals.Count == 0) {
      return false;
    }

    static bool IntervalsOverlap(NumericTagInterval a, NumericTagInterval b) {
      if (a.IsUnsigned != b.IsUnsigned) {
        return false;
      }
      return a.IsUnsigned
          ? a.UStart <= b.UEnd && b.UStart <= a.UEnd
          : a.SStart <= b.SEnd && b.SStart <= a.SEnd;
    }

    for (var i = 0; i < rangeIntervals.Count; ++i) {
      var ri = rangeIntervals[i];
      for (var j = i + 1; j < rangeIntervals.Count; ++j) {
        if (IntervalsOverlap(ri, rangeIntervals[j])) {
          return true;
        }
      }
      foreach (var pt in pointIntervals) {
        if (IntervalsOverlap(ri, pt)) {
          return true;
        }
      }
    }

    return false;
  }

  public static (string TagDisplayName, EquatableArray<string> MissingCases)
      ComputeMissingClosedDomainCases(
          ITypeSymbol? tagTypeSymbol,
          SwitchTagKind tagKind,
          bool isTagNullable,
          IReadOnlyList<TypedConstant> validCaseConstants,
          IReadOnlyList<TypedConstant> extraTagConstants,
          IReadOnlyList<NumericTagInterval> validRangeIntervals,
          bool hasDefaultCase,
          bool hasAnyValidCase) {
    if (hasDefaultCase || !hasAnyValidCase || tagTypeSymbol == null) {
      return ("", EquatableArray<string>.Empty);
    }

    var unwrapped = tagTypeSymbol.AsNonNullable();
    var allValid = validCaseConstants.Concat(extraTagConstants).ToArray();
    var hasNullCase = validCaseConstants.Any(c => c.IsNull || c.Value == null);

    if (tagKind == SwitchTagKind.ENUM &&
        unwrapped.IsEnum(out var enumUnderlying) &&
        !unwrapped.HasAttribute<FlagsAttribute>()) {
      var coveredKeys = new HashSet<ulong>();
      foreach (var c in allValid) {
        if (!c.IsNull &&
            TryGetEnumConstantKey_(c.Value, enumUnderlying, out var key)) {
          coveredKeys.Add(key);
        }
      }

      var missing = new List<string>();
      var seenMissingKeys = new HashSet<ulong>();
      foreach (var enumField in unwrapped.GetMembers().OfType<IFieldSymbol>()) {
        if (!enumField.HasConstantValue ||
            !TryGetEnumConstantKey_(enumField.ConstantValue, enumUnderlying, out var fieldKey)) {
          continue;
        }

        var isCoveredByRange = false;
        foreach (var r in validRangeIntervals) {
          if (enumUnderlying == IntegerType.UInt64) {
            if (r.IsUnsigned && fieldKey >= r.UStart && fieldKey <= r.UEnd) {
              isCoveredByRange = true;
              break;
            }
          } else {
            var signedField = unchecked((long) fieldKey);
            if (!r.IsUnsigned && signedField >= r.SStart && signedField <= r.SEnd) {
              isCoveredByRange = true;
              break;
            }
          }
        }

        if (!coveredKeys.Contains(fieldKey) &&
            !isCoveredByRange &&
            seenMissingKeys.Add(fieldKey)) {
          missing.Add(enumField.Name);
        }
      }

      if (isTagNullable && !hasNullCase) {
        missing.Add("null");
      }

      var displayName = unwrapped.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
      return (displayName + (isTagNullable ? "?" : ""), missing.ToEquatableArray());
    }

    if (unwrapped.SpecialType == SpecialType.System_Boolean) {
      var hasFalse = false;
      var hasTrue = false;
      foreach (var c in allValid) {
        if (!c.IsNull && c.Value is bool b) {
          if (b) {
            hasTrue = true;
          } else {
            hasFalse = true;
          }
        }
      }

      var missing = new List<string>();
      if (!hasFalse) {
        missing.Add("false");
      }
      if (!hasTrue) {
        missing.Add("true");
      }
      if (isTagNullable && !hasNullCase) {
        missing.Add("null");
      }

      return (isTagNullable ? "bool?" : "bool", missing.ToEquatableArray());
    }

    return ("", EquatableArray<string>.Empty);
  }

  private static bool TryGetEnumConstantKey_(
      object? value,
      IntegerType underlyingType,
      out ulong key) {
    if (value == null) {
      key = 0;
      return false;
    }

    if (underlyingType == IntegerType.UInt64 || value is ulong) {
      key = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
      return true;
    }

    key = unchecked((ulong) Convert.ToInt64(value, CultureInfo.InvariantCulture));
    return true;
  }
}

