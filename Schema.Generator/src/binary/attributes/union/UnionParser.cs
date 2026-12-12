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

    UnionCaseModel? parsedDefaultCase = null;
    ITypeSymbol? parsedDefaultTargetType = null;

    foreach (var attributeData in memberBetterSymbol.Symbol.GetAttributes()) {
      if (attributeData.AttributeClass == null) {
        continue;
      }

      if (attributeData.AttributeClass.IsType<SwitchDefaultAttribute>()) {
        if (attributeData.ConstructorArguments.Length != 1) {
          continue;
        }

        var defaultTargetConst = attributeData.ConstructorArguments[0];
        if (defaultTargetConst.IsNull || defaultTargetConst.Value == null) {
          parsedDefaultCase = new UnionCaseModel(
              TagLiteral: "",
              IsNullCase: true,
              NonNullableTargetQualifiedName: "",
              IsTargetChild: false,
              IsTargetStruct: false,
              IsTargetValid: true);
          parsedDefaultTargetType = null;
        } else if (defaultTargetConst.Value is ITypeSymbol defaultTargetSymbol) {
          var nonNullableDefaultSymbol = defaultTargetSymbol.AsNonNullable();
          var isDefaultValid =
              nonNullableDefaultSymbol.TypeKind is TypeKind.Class or TypeKind.Struct &&
              nonNullableDefaultSymbol is not INamedTypeSymbol { IsUnboundGenericType: true } &&
              !nonNullableDefaultSymbol.IsAbstract &&
              !nonNullableDefaultSymbol.IsKnownStruct(out _) &&
              nonNullableDefaultSymbol.IsAtLeastAsBinaryConvertibleAs(
                  containerTypeSymbol) &&
              (declaredIsObject ||
               IsAssignableTo_(nonNullableDefaultSymbol,
                               declaredTargetNonNullableType));

          var isDefaultChild = false;
          if (nonNullableDefaultSymbol.IsChild(out var expectedDefaultParentTypeSymbol)) {
            if (containerTypeSymbol.Implements(expectedDefaultParentTypeSymbol)) {
              isDefaultChild = true;
            } else {
              memberBetterSymbol.ReportDiagnostic(
                  Rules.ChildTypeCanOnlyBeContainedInParent);
            }
          }

          var defaultQualifiedName =
              containerTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                  nonNullableDefaultSymbol);
          parsedDefaultTargetType = nonNullableDefaultSymbol;
          parsedDefaultCase = new UnionCaseModel(
              TagLiteral: "",
              IsNullCase: false,
              NonNullableTargetQualifiedName: defaultQualifiedName,
              IsTargetChild: isDefaultChild,
              IsTargetStruct: nonNullableDefaultSymbol.IsStruct(),
              IsTargetValid: isDefaultValid);
        }
        continue;
      }

      if (!attributeData.AttributeClass.IsType<SwitchCaseAttribute>()) {
        continue;
      }

      if (attributeData.ConstructorArguments.Length != 2) {
        continue;
      }

      var tagConstant = attributeData.ConstructorArguments[0];
      var targetConstant = attributeData.ConstructorArguments[1];

      var tagValidationStatus = ValidateTagConstant_(
          tagConstant,
          tagTypeSymbol,
          tagTypeInfo);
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
            IsTargetValid: true,
            TagValidationStatus: tagValidationStatus)));
        continue;
      }

      if (targetConstant.Value is not ITypeSymbol targetTypeSymbol) {
        continue;
      }

      var nonNullableTargetSymbol = targetTypeSymbol.AsNonNullable();
      var isTargetValid =
          nonNullableTargetSymbol.TypeKind is TypeKind.Class or TypeKind.Struct &&
          nonNullableTargetSymbol is not INamedTypeSymbol { IsUnboundGenericType: true } &&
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
          IsTargetValid: isTargetValid,
          TagValidationStatus: tagValidationStatus)));
    }

    var allWriteOrderInput = parsedDefaultCase != null
        ? parsedCases.Append((parsedDefaultTargetType, parsedDefaultCase)).ToList()
        : parsedCases;
    var orderedAll = ComputeWriteOrders_(allWriteOrderInput);
    var cases = orderedAll.Take(parsedCases.Count).ToArray();
    var finalDefaultCase = parsedDefaultCase != null
        ? orderedAll[parsedCases.Count]
        : null;

    unionMemberType = new UnionMemberType(
        IsReadOnly: isReadOnly,
        IsNullable: isNullable,
        AccessChainToTag: accessChainToTag,
        IsTagReadOnly: tagTypeInfo.IsReadOnly,
        IsTagNullable: tagTypeInfo.IsNullable,
        Cases: cases.ToEquatableArray(),
        DefaultCase: finalDefaultCase);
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

  private static UnionTagValidationStatus ValidateTagConstant_(
      TypedConstant tagConstant,
      ITypeSymbol tagTypeSymbol,
      ITypeInfo tagTypeInfo) {
    if (tagConstant.IsNull || tagConstant.Value == null) {
      return tagTypeInfo.IsNullable
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.NULL_ON_NON_NULLABLE;
    }

    var unwrappedTagType = tagTypeSymbol.AsNonNullable();
    var valueType = tagConstant.Type?.AsNonNullable();
    if (valueType == null) {
      return UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (unwrappedTagType.TypeKind == TypeKind.Enum) {
      return SymbolEqualityComparer.Default.Equals(valueType, unwrappedTagType)
          ? UnionTagValidationStatus.VALID
          : UnionTagValidationStatus.TYPE_MISMATCH;
    }

    if (valueType.TypeKind == TypeKind.Enum) {
      return UnionTagValidationStatus.TYPE_MISMATCH;
    }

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

    if (unwrappedTagType.SpecialType is SpecialType.System_SByte
                                      or SpecialType.System_Byte
                                      or SpecialType.System_Int16
                                      or SpecialType.System_UInt16
                                      or SpecialType.System_Int32
                                      or SpecialType.System_UInt32
                                      or SpecialType.System_Int64
                                      or SpecialType.System_UInt64) {
      if (valueType.SpecialType == unwrappedTagType.SpecialType) {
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
          unwrappedTagType.SpecialType)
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

