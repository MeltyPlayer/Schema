using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.text;
using schema.util.symbols;

namespace schema.binary.parser;

public enum BulkStructKind {
  NONE,
  BYTE_ONLY,
  UNIFORM_WIDTH,
  MIXED_WIDTH,
}

internal readonly record struct BulkStructClassification(
    BulkStructKind Kind,
    int ComponentStride,
    Endianness? FixedEndianness,
    IntegerType? BitFieldBackingType = null);

internal static class BulkStructClassifier {
  public static BulkStructClassification Classify(
      INamedTypeSymbol structSymbol,
      BetterSymbolCache symbolCache) {
    if (structSymbol is not {
            IsValueType: true,
            IsUnmanagedType: true,
            IsAbstract: false,
            IsGenericType: false,
        }) {
      return default;
    }

    if (structSymbol.MemberNames.Any(m => m is "Read" or "Write" or "ReadNew")) {
      return default;
    }

    if (structSymbol.HasAttribute<BitFieldSchemaAttribute>()) {
      return ClassifyBitFieldStruct_(structSymbol, symbolCache);
    }

    if (structSymbol.HasAttribute<BinarySchemaAttribute>()) {
      return ClassifyBinarySchemaStruct_(structSymbol);
    }

    return default;
  }

  private static BulkStructClassification ClassifyBitFieldStruct_(
      INamedTypeSymbol structSymbol,
      BetterSymbolCache symbolCache) {
    if (structSymbol.HasAttribute<BinarySchemaAttribute>()) {
      return default;
    }

    var rawAttr = structSymbol.GetAttributeData<BitFieldSchemaAttribute>()
                              .FirstOrDefault();
    if (rawAttr == null) {
      return default;
    }

    IntegerType backingType;
    if (WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(rawAttr, out var typeSym) &&
        WireTypeSymbolConverter.TryToIntegerType(typeSym, out var wireInt)) {
      backingType = wireInt;
    } else if (rawAttr.ConstructorArguments.Length > 0 &&
               rawAttr.ConstructorArguments[0].Value is int rawInt) {
      backingType = (IntegerType) rawInt;
    } else {
      return default;
    }

    int byteSize;
    switch (backingType) {
      case IntegerType.Byte:
      case IntegerType.SByte:
        byteSize = 1;
        break;
      case IntegerType.Int16:
      case IntegerType.UInt16:
        byteSize = 2;
        break;
      case IntegerType.Int32:
      case IntegerType.UInt32:
        byteSize = 4;
        break;
      case IntegerType.Int64:
      case IntegerType.UInt64:
        byteSize = 8;
        break;
      default:
        return default;
    }

    Endianness? fixedEndian = null;
    foreach (var attr in structSymbol.GetAttributes()) {
      var attrClass = attr.AttributeClass;
      if (attrClass == null) {
        continue;
      }

      if (attrClass.Name == nameof(EndiannessAttribute) &&
          attrClass.ContainingNamespace.ToDisplayString() == "schema.binary.attributes") {
        if (attr.ConstructorArguments.Length == 1 &&
            attr.ConstructorArguments[0].Value is int endVal) {
          var parsedEnd = (Endianness) endVal;
          if (fixedEndian != null && fixedEndian.Value != parsedEnd) {
            return default;
          }
          fixedEndian = parsedEnd;
        } else {
          return default;
        }
      } else if (attrClass.Name == nameof(BomEndiannessAttribute) &&
                 attrClass.ContainingNamespace.ToDisplayString() == "schema.binary.attributes") {
        return default;
      }
    }

    return byteSize == 1
        ? new BulkStructClassification(BulkStructKind.BYTE_ONLY, 1, null, backingType)
        : new BulkStructClassification(BulkStructKind.UNIFORM_WIDTH, byteSize, fixedEndian, backingType);
  }

  private static BulkStructClassification ClassifyBinarySchemaStruct_(
      INamedTypeSymbol structSymbol) {
    if (structSymbol.IsChild(out _) || structSymbol.IsIndexed()) {
      return default;
    }

    var pack = 8;
    int? explicitSize = null;
    foreach (var attr in structSymbol.GetAttributes()) {
      var attrClass = attr.AttributeClass;
      if (attrClass == null) {
        continue;
      }

      var ns = attrClass.ContainingNamespace.ToDisplayString();
      if (ns == "schema.binary.attributes" ||
          (ns == "schema.binary" && attrClass.Name != nameof(BinarySchemaAttribute))) {
        return default;
      }

      if (attrClass.ToDisplayString() == typeof(StructLayoutAttribute).FullName) {
        if (attr.ConstructorArguments.Length > 0 &&
            attr.ConstructorArguments[0].Value is int rawKind &&
            (LayoutKind) rawKind != LayoutKind.Sequential) {
          return default;
        }

        foreach (var named in attr.NamedArguments) {
          if (named.Key == nameof(StructLayoutAttribute.Pack) &&
              named.Value.Value is int packVal &&
              packVal > 0) {
            pack = packVal;
          } else if (named.Key == nameof(StructLayoutAttribute.Size) &&
                     named.Value.Value is int sizeVal &&
                     sizeVal > 0) {
            explicitSize = sizeVal;
          }
        }
      }
    }

    foreach (var member in structSymbol.GetMembers()) {
      if (member is IMethodSymbol method && !method.IsStatic && HasAnyBinaryAttr_(method)) {
        return default;
      }
      if (member is IPropertySymbol prop &&
          !prop.IsStatic &&
          prop.HasAttribute<IgnoreAttribute>()) {
        return default;
      }
    }

    var fieldSizes = new List<int>();
    foreach (var field in structSymbol.GetMembers().OfType<IFieldSymbol>()) {
      if (field.IsStatic) {
        continue;
      }

      var assocProp = field.AssociatedSymbol as IPropertySymbol;
      if (HasAnyBinaryAttr_(field) ||
          (assocProp != null && HasAnyBinaryAttr_(assocProp))) {
        return default;
      }

      if (assocProp == null) {
        if (field.IsReadOnly) {
          return default;
        }
      } else if (assocProp.SetMethod == null) {
        return default;
      }

      if (!TryGetPrimitiveFieldByteSize_(field.Type, out var fieldByteSize)) {
        return default;
      }

      fieldSizes.Add(fieldByteSize);
    }

    if (fieldSizes.Count == 0) {
      return default;
    }

    var offset = 0;
    var maxAlign = 1;
    var firstSize = fieldSizes[0];
    var allSameWidth = true;

    foreach (var sz in fieldSizes) {
      if (sz != firstSize) {
        allSameWidth = false;
      }

      var align = Math.Min(pack, sz);
      if (align > 1 && offset % align != 0) {
        return default;
      }
      offset += sz;
      if (align > maxAlign) {
        maxAlign = align;
      }
    }

    if (maxAlign > 1 && offset % maxAlign != 0) {
      return default;
    }

    if (explicitSize is { } exSize && exSize != offset) {
      return default;
    }

    if (structSymbol.TryGetConst<int>(BinarySchemaOffsetsGenerator.SCHEMA_SIZE_NAME, out var schemaSize) &&
        offset != schemaSize) {
      return default;
    }

    if (allSameWidth) {
      return firstSize == 1
          ? new BulkStructClassification(BulkStructKind.BYTE_ONLY, 1, null)
          : new BulkStructClassification(BulkStructKind.UNIFORM_WIDTH, firstSize, null);
    }

    return new BulkStructClassification(BulkStructKind.MIXED_WIDTH, 0, null);
  }

  private static bool HasAnyBinaryAttr_(ISymbol symbol) {
    foreach (var attr in symbol.GetAttributes()) {
      var ns = attr.AttributeClass?.ContainingNamespace.ToDisplayString();
      if (ns != null && ns.StartsWith("schema.binary", StringComparison.Ordinal)) {
        return true;
      }
    }
    return false;
  }

  private static bool TryGetPrimitiveFieldByteSize_(ITypeSymbol type, out int size) {
    size = type.SpecialType switch {
        SpecialType.System_Byte or SpecialType.System_SByte => 1,
        SpecialType.System_Int16 or SpecialType.System_UInt16 => 2,
        SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Single => 4,
        SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Double => 8,
        _ => 0,
    };
    return size > 0;
  }
}
