using System;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.steps;
using schema.binary.text;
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
        if (primitiveMemberType.UseAltFormat) {
          return TryGetSize(
              primitiveMemberType.AltFormat.AsPrimitiveType(),
              out size);
        }

        return TryGetSize(primitiveMemberType.PrimitiveType, out size);
      }
      case IKnownStructMemberType knownStructMemberType: {
        size = GetSize(knownStructMemberType.KnownStruct);
        return true;
      }
      case IStringType stringType: {
        if (stringType.LengthSourceType is StringLengthType.Const &&
            TryGetEncodingCharLength(
                stringType.EncodingType,
                out var charSize)) {
          size = stringType.ConstLength * charSize;
          return true;
        }

        break;
      }
      case ISequenceMemberType sequenceType: {
        if (sequenceType.PointersToElements is { } pointersToElements) {
          if (sequenceType.LengthSourceType is SequenceLengthType
                  .ConstLength &&
              TryGetSize(pointersToElements.PointerType.AsPrimitiveType(), out var ptrSize)) {
            size = (int) sequenceType.ConstLength * ptrSize;
            return true;
          }

          break;
        }

        if (sequenceType.ArrayRank > 1 ||
            sequenceType.ElementType is ISequenceMemberType) {
          break;
        }

        if (sequenceType.LengthSourceType is SequenceLengthType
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

  public static int GetSize(SchemaIntegerType type)
    => SchemaTypeSpec.Get(type).ByteSize!.Value;

  public static int GetSize(SchemaNumberType type)
    => SchemaTypeSpec.Get(type).ByteSize!.Value;

  public static bool TryGetSize(SchemaIntegerType type, out int size)
    => SchemaTypeSpec.TryGetSize(type, out size);

  public static int GetSize(KnownStruct type)
    => SchemaTypeSpec.GetKnownStruct(type).ByteSize;

  public static bool TryGetSize(SchemaPrimitiveType primitiveType,
                                out int size) {
    if (primitiveType is SchemaPrimitiveType.Char) {
      return TryGetEncodingCharLength(StringEncodingType.Ascii, out size);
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
      case StringEncodingType.Ascii:
      case StringEncodingType.Latin1:
      case StringEncodingType.Windows1252:
        byteCount = text.Length + (nullTerm ? 1 : 0);
        return true;
      case StringEncodingType.Utf8:
        byteCount = System.Text.Encoding.UTF8.GetByteCount(text) +
                    (nullTerm ? 1 : 0);
        return true;
      case StringEncodingType.Utf16:
        byteCount = System.Text.Encoding.Unicode.GetByteCount(text) +
                    (nullTerm ? 2 : 0);
        return true;
      case StringEncodingType.Utf32:
        byteCount = System.Text.Encoding.UTF32.GetByteCount(text) +
                    (nullTerm ? 4 : 0);
        return true;
      default:
        byteCount = -1;
        return false;
    }
  }

  public static bool TryGetEncodingCharLength(
      StringEncodingType encodingType,
      out int charSize) {
    if (encodingType is StringEncodingType.Ascii
                     or StringEncodingType.Latin1
                     or StringEncodingType.Windows1252) {
      charSize = 1;
      return true;
    }

    charSize = default;
    return false;
  }

  public static bool TryGetSizeOfContainer(
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache,
      out int size) {
    if (typeSymbol.IsInterface()) {
      size = -1;
      return false;
    }

    if (typeSymbol.TryGetConst(
            BinarySchemaOffsetsGenerator.SCHEMA_SIZE_NAME,
            out size)) {
      return true;
    }

    if (typeSymbol.HasAttribute<BitFieldAttribute>()) {
      var bitFieldAttr = typeSymbol.GetAttributeData<BitFieldAttribute>().FirstOrDefault();
      if (bitFieldAttr?.ConstructorArguments.Length > 0 &&
          bitFieldAttr.ConstructorArguments[0].Value is int rawBackingType &&
          TryGetSize((SchemaIntegerType) rawBackingType, out size)) {
        return true;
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

      var container = BinarySchemaContainerParser.Instance.ParseContainer(
          symbolCache.FromType(typeSymbol));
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