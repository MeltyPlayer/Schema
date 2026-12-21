using System;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary;

internal enum KeyParseError {
  NONE = 0,
  INVALID_KEY = 1,
  DUPLICATE_KEY = 2,
}

internal static class SchemaKeyParser {
  public static bool TryParseConstant(
      TypedConstant constant,
      out SchemaKeyModel key,
      out bool isExplicitNull) {
    if (constant.IsNull || constant.Value == null) {
      isExplicitNull = true;
      key = SchemaKeyModel.None;
      return false;
    }

    isExplicitNull = false;
    if (constant.Kind == TypedConstantKind.Type) {
      key = SchemaKeyModel.None;
      return false;
    }

    return TryCreateFromTypeAndValue(constant.Type, constant.Value, out key);
  }

  public static bool TryParseInvocationArgument(
      ExpressionSyntax expression,
      SemanticModel semanticModel,
      out SchemaKeyModel key) {
    var constVal = semanticModel.GetConstantValue(expression);
    if (!constVal.HasValue || constVal.Value == null) {
      key = SchemaKeyModel.None;
      return false;
    }

    var typeSymbol = semanticModel.GetTypeInfo(expression).Type;
    return TryCreateFromTypeAndValue(typeSymbol, constVal.Value, out key);
  }

  public static bool TryCreateFromTypeAndValue(
      ITypeSymbol? typeSymbol,
      object? value,
      out SchemaKeyModel key) {
    if (value == null) {
      key = SchemaKeyModel.None;
      return false;
    }

    if (value is string str) {
      if (string.IsNullOrWhiteSpace(str)) {
        key = SchemaKeyModel.None;
        return false;
      }

      key = new SchemaKeyModel(
          SchemaKeyKind.STRING,
          str,
          null,
          null,
          null,
          0,
          null);
      return true;
    }

    if (typeSymbol is INamedTypeSymbol {
            TypeKind: TypeKind.Enum,
            EnumUnderlyingType: { } underlying
        } enumType &&
        TryExtractEnumBits_(underlying.SpecialType, value, out var bits)) {
      var underlyingQualified = underlying.SpecialType switch {
          SpecialType.System_SByte => "sbyte",
          SpecialType.System_Byte => "byte",
          SpecialType.System_Int16 => "short",
          SpecialType.System_UInt16 => "ushort",
          SpecialType.System_Int32 => "int",
          SpecialType.System_UInt32 => "uint",
          SpecialType.System_Int64 => "long",
          SpecialType.System_UInt64 => "ulong",
          _ => null,
      };
      if (underlyingQualified == null) {
        key = SchemaKeyModel.None;
        return false;
      }

      string? displayName = null;
      foreach (var member in enumType.GetMembers()) {
        if (member is IFieldSymbol {
                HasConstantValue: true,
                ConstantValue: { } fieldVal
            } field &&
            TryExtractEnumBits_(underlying.SpecialType, fieldVal, out var fBits) &&
            fBits == bits) {
          displayName = $"{enumType.Name}.{field.Name}";
          break;
        }
      }
      displayName ??= $"{enumType.Name}({value})";

      key = new SchemaKeyModel(
          SchemaKeyKind.ENUM,
          null,
          enumType.GetFullyQualifiedKey(),
          enumType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
          underlyingQualified,
          bits,
          displayName);
      return true;
    }

    key = SchemaKeyModel.None;
    return false;
  }

  public static bool TryParseDeferredAttribute(
      AttributeData attrData,
      out SchemaKeyModel key) {
    if (attrData.ConstructorArguments.Length < 1) {
      key = SchemaKeyModel.None;
      return false;
    }

    return TryParseConstant(attrData.ConstructorArguments[0], out key, out _);
  }

  public static bool TryParseEmitDeferredAttribute(
      AttributeData attrData,
      out SchemaKeyModel key,
      out uint align) {
    align = 0;
    foreach (var named in attrData.NamedArguments) {
      if (named.Key == nameof(WEmitDeferredAtAttribute.Align) &&
          named.Value.Value is uint u) {
        align = u;
        break;
      }
    }

    return TryParseDeferredAttribute(attrData, out key);
  }

  public static bool TryParseMarkLabelAttribute(
      AttributeData attrData,
      out SchemaKeyModel key)
    => TryParseDeferredAttribute(attrData, out key);

  public static bool TryParseKeyedPointerAttribute(
      AttributeData attrData,
      out SchemaKeyModel key)
    => TryParseDeferredAttribute(attrData, out key);

  public static void TryParseBaseDeferredNamedArg(
      AttributeData attrData,
      out bool hasBaseDeferred,
      out SchemaKeyModel key,
      out bool isInvalid)
    => TryParseNamedSchemaKeyArg_(
        attrData,
        nameof(IWPointerToAttribute.BaseDeferred),
        out hasBaseDeferred,
        out key,
        out isInvalid);

  public static void TryParseBaseLabelNamedArg(
      AttributeData attrData,
      out bool hasBaseLabel,
      out SchemaKeyModel key,
      out bool isInvalid)
    => TryParseNamedSchemaKeyArg_(
        attrData,
        nameof(IWPointerToAttribute.BaseLabel),
        out hasBaseLabel,
        out key,
        out isInvalid);

  private static void TryParseNamedSchemaKeyArg_(
      AttributeData attrData,
      string namedArgName,
      out bool hasArg,
      out SchemaKeyModel key,
      out bool isInvalid) {
    foreach (var named in attrData.NamedArguments) {
      if (named.Key != namedArgName) {
        continue;
      }

      if (TryParseConstant(named.Value, out key, out var isExplicitNull)) {
        hasArg = true;
        isInvalid = false;
        return;
      }

      if (isExplicitNull) {
        hasArg = false;
        key = SchemaKeyModel.None;
        isInvalid = false;
        return;
      }

      hasArg = true;
      key = SchemaKeyModel.None;
      isInvalid = true;
      return;
    }

    hasArg = false;
    key = SchemaKeyModel.None;
    isInvalid = false;
  }

  public static void TryParseProvideAttribute(
      AttributeData attrData,
      out ITypeSymbol? exportedType,
      out SchemaKeyModel key,
      out KeyParseError error) {
    exportedType = null;
    key = SchemaKeyModel.None;
    error = KeyParseError.NONE;

    var hasNamedKey = TryGetNamedKeyConstant_(attrData, out var namedKeyConstant);
    var ctorArgs = attrData.ConstructorArguments;
    var ctorParams = attrData.AttributeConstructor?.Parameters;

    if (ctorArgs.Length == 0 ||
        (ctorArgs.Length == 1 &&
         ctorParams is { Length: >= 1 } p &&
         p[0].Name == "exportedType")) {
      exportedType = ctorArgs.Length == 1 ? ctorArgs[0].Value as ITypeSymbol : null;
      if (hasNamedKey &&
          !TryParseConstant(namedKeyConstant, out key, out var isExplicitNull) &&
          !isExplicitNull) {
        error = KeyParseError.INVALID_KEY;
      }
      return;
    }

    if (ctorArgs.Length == 1) {
      // ProvideToContextAttribute(object key)
      if (hasNamedKey) {
        error = KeyParseError.DUPLICATE_KEY;
        return;
      }

      if (!TryParseConstant(ctorArgs[0], out key, out _)) {
        error = KeyParseError.INVALID_KEY;
      }
      return;
    }

    // ProvideToContextAttribute(Type? exportedType, object? key)
    exportedType = ctorArgs[0].Value as ITypeSymbol;
    if (hasNamedKey) {
      error = KeyParseError.DUPLICATE_KEY;
      return;
    }

    if (!TryParseConstant(ctorArgs[1], out key, out var isCtorNull) && !isCtorNull) {
      error = KeyParseError.INVALID_KEY;
    }
  }

  public static void TryParseInjectAttribute(
      AttributeData attrData,
      out SchemaKeyModel key,
      out KeyParseError error) {
    key = SchemaKeyModel.None;
    error = KeyParseError.NONE;

    var hasNamedKey = TryGetNamedKeyConstant_(attrData, out var namedKeyConstant);
    var ctorArgs = attrData.ConstructorArguments;

    if (ctorArgs.Length == 0) {
      if (hasNamedKey &&
          !TryParseConstant(namedKeyConstant, out key, out var isExplicitNull) &&
          !isExplicitNull) {
        error = KeyParseError.INVALID_KEY;
      }
      return;
    }

    if (hasNamedKey) {
      error = KeyParseError.DUPLICATE_KEY;
      return;
    }

    if (!TryParseConstant(ctorArgs[0], out key, out _)) {
      error = KeyParseError.INVALID_KEY;
    }
  }

  public static SchemaKeyModel? GetFirstMemberBaseDeferred(ISymbol memberSymbol)
    => GetFirstMemberBaseKey_(memberSymbol, nameof(IWPointerToAttribute.BaseDeferred));

  public static SchemaKeyModel? GetFirstMemberBaseLabel(ISymbol memberSymbol)
    => GetFirstMemberBaseKey_(memberSymbol, nameof(IWPointerToAttribute.BaseLabel));

  private static SchemaKeyModel? GetFirstMemberBaseKey_(
      ISymbol memberSymbol,
      string namedArgName) {
    foreach (var attrData in memberSymbol.GetAttributes()) {
      var cls = attrData.AttributeClass;
      if (cls == null) {
        continue;
      }

      if (cls.IsAttribute<WPointerToAttribute>() ||
          cls.IsAttribute<WPointerToOrNullAttribute>() ||
          cls.IsAttribute<WPointerToLabelAttribute>() ||
          cls.IsAttribute<WPointerToLabelOrNullAttribute>() ||
          cls.IsAttribute<WPointerToDeferredAttribute>() ||
          cls.IsAttribute<WPointerToDeferredOrNullAttribute>() ||
          cls.IsAttribute<PointersToElementsAttribute>() ||
          cls.IsAttribute<PointersToElementsOrNullAttribute>()) {
        TryParseNamedSchemaKeyArg_(
            attrData,
            namedArgName,
            out var hasArg,
            out var key,
            out var isInvalid);
        if (hasArg && !isInvalid) {
          return key;
        }
      }
    }

    return null;
  }

  public static SchemaKeyModel GetMemberDeferKey(ISymbol memberSymbol) {
    foreach (var attrData in memberSymbol.GetAttributes()) {
      if (attrData.AttributeClass?.IsType<WDeferToAttribute>() == true &&
          TryParseDeferredAttribute(attrData, out var key)) {
        return key;
      }
    }

    return SchemaKeyModel.None;
  }

  public static string FormatPartitionedProvideKey(string typeKey, SchemaKeyModel key)
    => key.IsEmpty ? typeKey : $"{typeKey}@{key.CanonicalKey}";

  private static bool TryGetNamedKeyConstant_(
      AttributeData attrData,
      out TypedConstant constant) {
    foreach (var named in attrData.NamedArguments) {
      if (named.Key == nameof(ProvideToContextAttribute.Key)) {
        constant = named.Value;
        return true;
      }
    }

    constant = default;
    return false;
  }

  private static bool TryExtractEnumBits_(
      SpecialType underlyingType,
      object value,
      out ulong bits) {
    switch (underlyingType) {
      case SpecialType.System_SByte when value is sbyte v:
        bits = unchecked((byte) v);
        return true;
      case SpecialType.System_Byte when value is byte v:
        bits = v;
        return true;
      case SpecialType.System_Int16 when value is short v:
        bits = unchecked((ushort) v);
        return true;
      case SpecialType.System_UInt16 when value is ushort v:
        bits = v;
        return true;
      case SpecialType.System_Int32 when value is int v:
        bits = unchecked((uint) v);
        return true;
      case SpecialType.System_UInt32 when value is uint v:
        bits = v;
        return true;
      case SpecialType.System_Int64 when value is long v:
        bits = unchecked((ulong) v);
        return true;
      case SpecialType.System_UInt64 when value is ulong v:
        bits = v;
        return true;
      default:
        bits = 0;
        return false;
    }
  }
}
