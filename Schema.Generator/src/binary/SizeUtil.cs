using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.steps;
using schema.util.symbols;

namespace schema.binary;

public static class SizeUtil {
  public static bool TryGetSizeOfType(IMemberType type, out int size) {
    switch (type) {
      case IFloatMemberType { FixedPoint: { } fixedPoint }: {
        size = GetSize(fixedPoint.IntegerType);
        return true;
      }
      case IPrimitiveMemberType primitiveMemberType: {
        if (primitiveMemberType is IIntegerMemberType { BomBigEndian: not null }) {
          size = 2;
          return true;
        }
        if (primitiveMemberType is IIntegerMemberType { DynamicFormatWidthChain: not null } ||
            primitiveMemberType.DynamicFormatNumberChain != null) {
          break;
        }

        if (primitiveMemberType.UseAltFormat) {
          return TryGetSize(
              primitiveMemberType.AltFormat.AsPrimitiveType(),
              out size);
        }

        return TryGetSize(primitiveMemberType.PrimitiveType, out size);
      }
      case IKnownStructMemberType knownStructMemberType: {
        if (knownStructMemberType.DynamicFormatNumberChain != null) {
          break;
        }

        if (knownStructMemberType.NumberFormat != NumberType.Undefined &&
            SchemaTypeSpec.TryGetKnownStructComponentCount(
                knownStructMemberType.KnownStruct,
                out var componentCount)) {
          if (TryGetSize(
                  knownStructMemberType.NumberFormat.AsPrimitiveType(),
                  out var componentSize)) {
            size = componentCount * componentSize;
            return true;
          }

          break;
        }

        size = GetSize(knownStructMemberType.KnownStruct);
        return true;
      }
      case IStringType stringType: {
        if (stringType.LengthSourceType is StringCountType.Const) {
          if (stringType.IsByteLength) {
            size = checked((int) stringType.ConstLength);
            return true;
          }

          if (TryGetEncodingCharLength(
                  stringType.EncodingType,
                  out var charSize)) {
            size = checked((int) stringType.ConstLength * charSize);
            return true;
          }
        }

        break;
      }
      case ISequenceMemberType sequenceType: {
        if (sequenceType.PointersToElements != null ||
            sequenceType.NextOffset != null) {
          break;
        }

        if (sequenceType.IsStructOfArrays &&
            ((sequenceType.ElementType is IContainerMemberType {
                 HasUniformSoaStride: false,
             }) ||
             (sequenceType.ElementType is ITupleMemberType {
                 HasUniformSoaStride: false,
             }))) {
          break;
        }

        if (sequenceType.ArrayRank > 1 ||
            sequenceType.ElementType is ISequenceMemberType ||
            sequenceType.ElementAlignStart != null ||
            sequenceType.ElementAlignEnd != null) {
          break;
        }

        if (sequenceType.LengthSourceType is SequenceCountType
                .ConstLength) {
          if (sequenceType.IsByteLength) {
            if (TryGetSizeOfType(sequenceType.ElementType, out var elementSize) &&
                elementSize > 0 &&
                sequenceType.ConstLength % (uint) elementSize == 0) {
              size = (int) sequenceType.ConstLength;
              return true;
            }
          } else if (TryGetSizeOfType(sequenceType.ElementType, out var elementSize)) {
            size = (int) sequenceType.ConstLength * elementSize;
            return true;
          }
        }

        break;
      }
      case ITupleMemberType tupleType: {
        if (tupleType.HasUnsupportedElement || tupleType.Elements.Count == 0) {
          break;
        }

        var totalSize = 0;
        var allStatic = true;
        foreach (var elem in tupleType.Elements) {
          if (elem.MemberType == null ||
              !TryGetSizeOfType(elem.MemberType, out var elemSize) ||
              elemSize < 0) {
            allStatic = false;
            break;
          }
          totalSize += elemSize;
        }

        if (allStatic) {
          size = totalSize;
          return true;
        }

        break;
      }
      case IContainerMemberType containerType: {
        if (containerType.StaticSizeInBytes is { } staticSize) {
          size = staticSize;
          return true;
        }

        break;
      }
    }

    size = -1;
    return false;
  }

  public static int GetSize(IntegerType type)
    => SchemaTypeSpec.Get(type).ByteSize!.Value;

  public static int GetSize(NumberType type)
    => SchemaTypeSpec.Get(type).ByteSize!.Value;

  public static bool TryGetSize(IntegerType type, out int size)
    => SchemaTypeSpec.TryGetSize(type, out size);

  public static int GetSize(KnownStruct type)
    => SchemaTypeSpec.GetKnownStruct(type).ByteSize;

  public static bool TryGetSize(SchemaPrimitiveType primitiveType,
                                out int size) {
    if (primitiveType is SchemaPrimitiveType.Char) {
      return TryGetEncodingCharLength(TextEncoding.Ascii, out size);
    }

    if (SchemaTypeSpec.TryGet(primitiveType, out var spec) &&
        spec.ByteSize is { } byteSize) {
      size = byteSize;
      return true;
    }

    size = -1;
    return false;
  }

  public static bool TryGetFixedExpectationByteCount(
      FixedExpectationModel expectation,
      out int byteCount) {
    if (expectation.Kind == FixedExpectationKind.BYTES) {
      byteCount = expectation.ExpectedBytes.Count;
      return true;
    }

    var text = expectation.MagicValue ?? "";
    var nullTerm = expectation.MagicNullTerminated;
    switch (expectation.MagicEncoding) {
      case TextEncoding.Ascii:
      case TextEncoding.Latin1:
      case TextEncoding.Windows1252:
        byteCount = text.Length + (nullTerm ? 1 : 0);
        return true;
      case TextEncoding.Utf8:
        byteCount = System.Text.Encoding.UTF8.GetByteCount(text) +
                    (nullTerm ? 1 : 0);
        return true;
      case TextEncoding.Utf16:
        byteCount = System.Text.Encoding.Unicode.GetByteCount(text) +
                    (nullTerm ? 2 : 0);
        return true;
      case TextEncoding.Utf32:
        byteCount = System.Text.Encoding.UTF32.GetByteCount(text) +
                    (nullTerm ? 4 : 0);
        return true;
      default:
        byteCount = -1;
        return false;
    }
  }

  public static bool TryGetEncodingCharLength(
      TextEncoding encodingType,
      out int charSize) {
    if (encodingType is TextEncoding.Ascii
                     or TextEncoding.Latin1
                     or TextEncoding.Windows1252) {
      charSize = 1;
      return true;
    }

    charSize = default;
    return false;
  }

  [ThreadStatic]
  private static HashSet<INamedTypeSymbol>? activeContainerSizes_;

  public static bool TryGetSizeOfContainer(
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache,
      out int size) {
    if (symbolCache.TryGetCachedContainerSize(
            typeSymbol,
            out var cachedHasSize,
            out size)) {
      return cachedHasSize;
    }

    var active = activeContainerSizes_ ??=
        new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    if (!active.Add(typeSymbol)) {
      size = -1;
      return false;
    }

    bool hasSize;
    try {
      hasSize = TryGetSizeOfContainerUncached_(typeSymbol, symbolCache, out size);
    } finally {
      active.Remove(typeSymbol);
    }
    symbolCache.CacheContainerSize(typeSymbol, hasSize, size);
    return hasSize;
  }

  private static bool TryGetSizeOfContainerUncached_(
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache,
      out int size) {
    if (typeSymbol.IsInterface()) {
      size = -1;
      return false;
    }

    if (typeSymbol.TryGetConst(
            BinarySchemaConstants.SCHEMA_SIZE_NAME,
            out size)) {
      return true;
    }

    if (typeSymbol.HasAttribute<BitFieldSchemaAttribute>()) {
      var bitFieldAttr = typeSymbol.GetAttributeData<BitFieldSchemaAttribute>().FirstOrDefault();
      if (bitFieldAttr != null) {
        if (WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
                bitFieldAttr,
                out var typeSym) &&
            WireTypeSymbolConverter.TryToIntegerType(
                typeSym,
                out var wireBackingType) &&
            TryGetSize(wireBackingType, out size)) {
          return true;
        }

        if (bitFieldAttr.ConstructorArguments.Length > 0 &&
            bitFieldAttr.ConstructorArguments[0].Value is int rawBackingType &&
            TryGetSize((IntegerType) rawBackingType, out size)) {
          return true;
        }
      }
    }

    if (!typeSymbol.Locations.Any(l => l.IsInSource) ||
        !typeSymbol.HasAttribute<BinarySchemaAttribute>()) {
      size = -1;
      return false;
    }

    try {
      if (typeSymbol.IsRecursive()) {
        size = -1;
        return false;
      }

      var container = symbolCache.GetOrParseContainer(
          typeSymbol,
          BinarySchemaContainerParser.Instance);
      container.ToBinarySteps()
               .TryToGetMemberOffsetsAndContainerSize(
                   out _,
                   out var containerSize);
      if (containerSize != null) {
        size = containerSize.Value;
        return true;
      }
    } catch { }

    size = -1;
    return false;
  }
}