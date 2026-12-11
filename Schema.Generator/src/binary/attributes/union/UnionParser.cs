using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.attributes;

internal static class UnionParser {
  public static bool TryParseUnionMember(
      IBetterSymbol memberBetterSymbol,
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      ITypeInfo memberTypeInfo,
      bool isReadOnly,
      bool isNullable,
      out UnionMemberType? unionMemberType) {
    var switchOnAttr = memberBetterSymbol.GetAttribute<SwitchOnAttribute>();
    if (switchOnAttr == null) {
      unionMemberType = null;
      return false;
    }

    var containerTypeSymbol = containerBetterSymbol.TypedSymbol;
    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            memberBetterSymbol,
            containerBetterSymbol,
            switchOnAttr.TagMemberName,
            memberBetterSymbol.Name,
            assertOrder: true,
            assertAllUseSchema: false,
            out var accessChainToTag,
            out _,
            out var tagTypeSymbol,
            out var tagTypeInfo)) {
      unionMemberType = null;
      return false;
    }

    var parsedCases = new List<(ITypeSymbol? Type, UnionCaseModel Model)>();
    var declaredTargetNonNullableType = memberTypeInfo.TypeSymbol.AsNonNullable();
    var declaredIsObject =
        declaredTargetNonNullableType.SpecialType == SpecialType.System_Object;

    foreach (var attributeData in memberBetterSymbol.Symbol.GetAttributes()) {
      if (attributeData.AttributeClass == null ||
          !attributeData.AttributeClass.IsType<SwitchCaseAttribute>()) {
        continue;
      }

      if (attributeData.ConstructorArguments.Length != 2) {
        continue;
      }

      var tagConstant = attributeData.ConstructorArguments[0];
      var targetConstant = attributeData.ConstructorArguments[1];

      var tagLiteral = FormatTagLiteral_(tagConstant,
                                         tagTypeSymbol,
                                         tagTypeInfo,
                                         containerTypeSymbol);

      if (targetConstant.IsNull || targetConstant.Value == null) {
        parsedCases.Add((null, new UnionCaseModel(
            TagLiteral: tagLiteral,
            IsNullCase: true,
            NonNullableTargetQualifiedName: "",
            IsTargetChild: false,
            IsTargetStruct: false,
            IsTargetValid: true)));
        continue;
      }

      if (targetConstant.Value is not ITypeSymbol targetTypeSymbol) {
        continue;
      }

      var nonNullableTargetSymbol = targetTypeSymbol.AsNonNullable();
      var isTargetValid =
          nonNullableTargetSymbol.TypeKind is TypeKind.Class or TypeKind.Struct &&
          !nonNullableTargetSymbol.IsAbstract &&
          !nonNullableTargetSymbol.IsKnownStruct(out _) &&
          nonNullableTargetSymbol.IsAtLeastAsBinaryConvertibleAs(
              containerTypeSymbol) &&
          (declaredIsObject ||
           IsAssignableTo_(nonNullableTargetSymbol,
                           declaredTargetNonNullableType));

      var isTargetChild = false;
      if (nonNullableTargetSymbol.IsChild(out var expectedParentTypeSymbol)) {
        if (containerTypeSymbol.Implements(expectedParentTypeSymbol)) {
          isTargetChild = true;
        } else {
          memberBetterSymbol.ReportDiagnostic(
              Rules.ChildTypeCanOnlyBeContainedInParent);
        }
      }

      var qualifiedName =
          containerTypeSymbol.GetQualifiedNameFromCurrentSymbol(
              nonNullableTargetSymbol);

      parsedCases.Add((nonNullableTargetSymbol, new UnionCaseModel(
          TagLiteral: tagLiteral,
          IsNullCase: false,
          NonNullableTargetQualifiedName: qualifiedName,
          IsTargetChild: isTargetChild,
          IsTargetStruct: nonNullableTargetSymbol.IsStruct(),
          IsTargetValid: isTargetValid)));
    }

    var cases = ComputeWriteOrders_(parsedCases);

    unionMemberType = new UnionMemberType(
        IsReadOnly: isReadOnly,
        IsNullable: isNullable,
        AccessChainToTag: accessChainToTag,
        IsTagReadOnly: tagTypeInfo.IsReadOnly,
        IsTagNullable: tagTypeInfo.IsNullable,
        Cases: cases.ToEquatableArray());
    return true;
  }

  private static UnionCaseModel[] ComputeWriteOrders_(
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
              IsAssignableTo_(otherType, candidateType)) {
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

  private static bool IsAssignableTo_(
      ITypeSymbol sourceType,
      ITypeSymbol targetType) {
    if (SymbolEqualityComparer.Default.Equals(sourceType, targetType)) {
      return true;
    }

    if (sourceType.AllInterfaces.Any(
            i => SymbolEqualityComparer.Default.Equals(i, targetType))) {
      return true;
    }

    var baseType = sourceType.BaseType;
    while (baseType != null) {
      if (SymbolEqualityComparer.Default.Equals(baseType, targetType)) {
        return true;
      }
      baseType = baseType.BaseType;
    }

    return false;
  }

  private static string FormatTagLiteral_(
      TypedConstant tagConstant,
      ITypeSymbol tagTypeSymbol,
      ITypeInfo tagTypeInfo,
      INamedTypeSymbol containerTypeSymbol) {
    if (tagConstant.IsNull || tagConstant.Value == null) {
      return "null";
    }

    var unwrappedTagType = tagTypeSymbol.AsNonNullable();
    if (unwrappedTagType.IsEnum(out _)) {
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
        _ => FormatNumericTagLiteral_(tagConstant.Value, tagTypeInfo),
    };
  }

  private static string FormatNumericTagLiteral_(
      object value,
      ITypeInfo tagTypeInfo) {
    var text = value is IFormattable formattable
        ? formattable.ToString(null, CultureInfo.InvariantCulture)
        : value.ToString() ?? "0";
    var wrappedText = text.StartsWith("-", StringComparison.Ordinal)
        ? $"({text})"
        : text;

    if (tagTypeInfo is not IPrimitiveTypeInfo primitiveTypeInfo) {
      return text;
    }

    return primitiveTypeInfo.PrimitiveType switch {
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

