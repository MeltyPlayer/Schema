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
    var accessChainToTag = AccessChainUtil.GetAccessChainForRelativeMember(
        memberBetterSymbol,
        containerBetterSymbol,
        switchOnAttr.TagMemberName,
        memberBetterSymbol.Name,
        assertOrder: true,
        assertAllUseSchema: false,
        out _,
        out var tagTypeSymbol,
        out var tagTypeInfo);

    var cases = new List<UnionCaseModel>();
    var declaredTargetNonNullableType = memberTypeInfo.TypeSymbol.AsNonNullable();
    var declaredIsObject =
        declaredTargetNonNullableType.SpecialType == SpecialType.System_Object;

    foreach (var attributeData in memberBetterSymbol.Symbol.GetAttributes()) {
      if (attributeData.AttributeClass == null ||
          !attributeData.AttributeClass.IsType<UnionCaseAttribute>()) {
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
        cases.Add(new UnionCaseModel(
            TagLiteral: tagLiteral,
            IsNullCase: true,
            NonNullableTargetQualifiedName: "",
            IsTargetChild: false,
            IsTargetStruct: false,
            IsTargetValid: true));
        continue;
      }

      if (targetConstant.Value is not ITypeSymbol targetTypeSymbol) {
        continue;
      }

      var nonNullableTargetSymbol = targetTypeSymbol.AsNonNullable();
      var isTargetValid =
          nonNullableTargetSymbol.TypeKind is TypeKind.Class or TypeKind.Struct &&
          !nonNullableTargetSymbol.IsAbstract &&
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

      cases.Add(new UnionCaseModel(
          TagLiteral: tagLiteral,
          IsNullCase: false,
          NonNullableTargetQualifiedName: qualifiedName,
          IsTargetChild: isTargetChild,
          IsTargetStruct: nonNullableTargetSymbol.IsStruct(),
          IsTargetValid: isTargetValid));
    }

    unionMemberType = new UnionMemberType(
        IsReadOnly: isReadOnly,
        IsNullable: isNullable,
        AccessChainToTag: accessChainToTag,
        IsTagReadOnly: tagTypeInfo.IsReadOnly,
        IsTagNullable: tagTypeInfo.IsNullable,
        Cases: cases.ToEquatableArray());
    return true;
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
        SchemaPrimitiveType.SBYTE  => $"(sbyte) {wrappedText}",
        SchemaPrimitiveType.BYTE   => $"(byte) {wrappedText}",
        SchemaPrimitiveType.INT16  => $"(short) {wrappedText}",
        SchemaPrimitiveType.UINT16 => $"(ushort) {wrappedText}",
        SchemaPrimitiveType.INT32  => text,
        SchemaPrimitiveType.UINT32 => $"(uint) {wrappedText}",
        SchemaPrimitiveType.INT64  => $"(long) {wrappedText}",
        SchemaPrimitiveType.UINT64 => $"(ulong) {wrappedText}",
        SchemaPrimitiveType.SINGLE => value is float f
            ? $"{f.ToString("R", CultureInfo.InvariantCulture)}f"
            : $"(float) {wrappedText}",
        SchemaPrimitiveType.DOUBLE => value is double d
            ? d.ToString("R", CultureInfo.InvariantCulture)
            : $"(double) {wrappedText}",
        _ => text,
    };
  }
}

