using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary;
using schema.util.sequences;


namespace schema.util.symbols;

public static class IsExtensions {
  public static bool IsEnum(this ISymbol symbol,
                            out IntegerType underlyingType) {
    var underlyingSymbol = (symbol as INamedTypeSymbol)?.EnumUnderlyingType;
    if (underlyingSymbol == null) {
      underlyingType = default;
      return false;
    }

    var returnStatus = underlyingSymbol.IsPrimitive(out var primitiveType) &&
                       primitiveType != SchemaPrimitiveType.Undefined;
    underlyingType = primitiveType.AsIntegerType();
    return returnStatus;
  }

  public static bool IsPrimitive(this ISymbol symbol,
                                 out SchemaPrimitiveType primitiveType) {
    var typeSymbol = symbol as ITypeSymbol;

    if (typeSymbol?.TypeKind == TypeKind.Enum) {
      primitiveType = SchemaPrimitiveType.Enum;
      return true;
    }

    primitiveType = typeSymbol?.SpecialType switch {
        SpecialType.System_Boolean => SchemaPrimitiveType.Boolean,
        SpecialType.System_Char    => SchemaPrimitiveType.Char,
        SpecialType.System_SByte   => SchemaPrimitiveType.SByte,
        SpecialType.System_Byte    => SchemaPrimitiveType.Byte,
        SpecialType.System_Int16   => SchemaPrimitiveType.Int16,
        SpecialType.System_UInt16  => SchemaPrimitiveType.UInt16,
        SpecialType.System_Int32   => SchemaPrimitiveType.Int32,
        SpecialType.System_UInt32  => SchemaPrimitiveType.UInt32,
        SpecialType.System_Int64   => SchemaPrimitiveType.Int64,
        SpecialType.System_UInt64  => SchemaPrimitiveType.UInt64,
        SpecialType.System_Single  => SchemaPrimitiveType.Single,
        SpecialType.System_Double  => SchemaPrimitiveType.Double,
        SpecialType.System_Decimal => SchemaPrimitiveType.Decimal,
        _                          => SchemaPrimitiveType.Undefined
    };
    if (primitiveType == SchemaPrimitiveType.Undefined &&
        typeSymbol is {
            SpecialType: SpecialType.None,
            ContainingNamespace: {
                Name: "System",
                ContainingNamespace.IsGlobalNamespace: true
            }
        }) {
      primitiveType = typeSymbol.Name switch {
          "Half"    => SchemaPrimitiveType.SystemHalf,
          "Int128"  => SchemaPrimitiveType.Int128,
          "UInt128" => SchemaPrimitiveType.UInt128,
          _         => SchemaPrimitiveType.Undefined,
      };
    }
    return primitiveType != SchemaPrimitiveType.Undefined;
  }

  public static bool IsClass(this ISymbol symbol)
    => symbol is INamedTypeSymbol { TypeKind: TypeKind.Class };

  public static bool IsAbstractClass(this ISymbol symbol)
    => symbol is INamedTypeSymbol {
        IsAbstract: true, TypeKind: TypeKind.Class
    };

  public static bool IsInterface(this ISymbol symbol)
    => symbol is INamedTypeSymbol { TypeKind: TypeKind.Interface };

  public static bool IsStruct(this ISymbol symbol)
    => symbol is INamedTypeSymbol { TypeKind: TypeKind.Struct };

  public static bool IsString(this ISymbol symbol)
    => symbol is ITypeSymbol { SpecialType: SpecialType.System_String };

  public static bool IsGenericZipped(this ISymbol symbol,
                                     out IEnumerable<(ITypeParameterSymbol,
                                         ITypeSymbol)> typeParamsAndArgs) {
    if (symbol is INamedTypeSymbol { IsGenericType: true } namedTypeSymbol) {
      typeParamsAndArgs = namedTypeSymbol.GetTypeParamsAndArgs();
      return true;
    }

    typeParamsAndArgs = default;
    return false;
  }

  public static bool IsGeneric(
      this ISymbol symbol,
      out ImmutableArray<ITypeParameterSymbol> typeParameterSymbols,
      out ImmutableArray<ITypeSymbol> typeArgumentSymbols) {
    if (symbol is INamedTypeSymbol { IsGenericType: true } namedTypeSymbol) {
      typeParameterSymbols = namedTypeSymbol.TypeParameters;
      typeArgumentSymbols = namedTypeSymbol.TypeArguments;
      return true;
    }

    typeParameterSymbols = default;
    typeArgumentSymbols = default;
    return false;
  }

  public static bool IsGenericTypeParameter(
      this ISymbol symbol,
      out ITypeParameterSymbol typeParameterSymbol) {
    if (symbol is not ITypeParameterSymbol tps) {
      typeParameterSymbol = default;
      return false;
    }

    typeParameterSymbol = tps;
    return true;
  }

  public static bool IsArray(this ISymbol symbol,
                             out ITypeSymbol elementType) {
    var arrayTypeSymbol = symbol as IArrayTypeSymbol;
    elementType = arrayTypeSymbol != null
        ? arrayTypeSymbol.ElementType
        : default;
    return arrayTypeSymbol != null;
  }

  public static bool IsTuple(this ISymbol symbol,
                             out IEnumerable<IFieldSymbol> tupleParameters) {
    if (symbol is INamedTypeSymbol { IsTupleType: true } namedTypeSymbol) {
      tupleParameters = namedTypeSymbol.TupleElements;
      return true;
    }

    tupleParameters = default;
    return false;
  }

  public static bool IsSequence(this ISymbol symbol,
                                out ITypeSymbol elementType,
                                out SequenceType sequenceType) {
    if (symbol is IArrayTypeSymbol arrayTypeSymbol) {
      elementType = arrayTypeSymbol.ElementType;
      sequenceType = arrayTypeSymbol.Rank > 1
          ? SequenceType.MULTI_DIM_ARRAY
          : SequenceType.MUTABLE_ARRAY;
      return true;
    }

    if (symbol is not ITypeSymbol { SpecialType: SpecialType.None }) {
      elementType = default;
      sequenceType = default;
      return false;
    }

    if (symbol is INamedTypeSymbol {
            IsGenericType: true,
            TypeArguments.Length: 1,
            ContainingNamespace: {
                Name: "System",
                ContainingNamespace.IsGlobalNamespace: true
            }
        } memoryType) {
      if (memoryType.Name == "Memory") {
        elementType = memoryType.TypeArguments[0];
        sequenceType = SequenceType.MEMORY;
        return true;
      }

      if (memoryType.Name == "ReadOnlyMemory") {
        elementType = memoryType.TypeArguments[0];
        sequenceType = SequenceType.READ_ONLY_MEMORY;
        return true;
      }
    }

    if (symbol.Implements(typeof(ImmutableArray<>),
                          out var immutableArrayTypeV2)) {
      elementType = immutableArrayTypeV2.TypeArguments.ToArray()[0];
      sequenceType = SequenceType.IMMUTABLE_ARRAY;
      return true;
    }

    if (symbol.Implements(typeof(ISchemaSequence<,>), out var sequenceTypeV2)) {
      elementType = sequenceTypeV2.TypeArguments.ToArray()[1];
      sequenceType = SequenceType.MUTABLE_SEQUENCE;
      return true;
    }

    if (symbol.Implements(typeof(IConstLengthSchemaSequence<,>),
                          out var constLengthSequenceTypeV2)) {
      elementType = constLengthSequenceTypeV2.TypeArguments.ToArray()[1];
      sequenceType = SequenceType.CONST_LENGTH_MUTABLE_SEQUENCE;
      return true;
    }

    if (symbol.Implements(typeof(IReadOnlySchemaSequence<,>),
                          out var readOnlySequence)) {
      elementType = readOnlySequence.TypeArguments.ToArray()[1];
      sequenceType = SequenceType.READ_ONLY_SEQUENCE;
      return true;
    }

    if (symbol.Implements(typeof(List<>), out var listTypeV2)) {
      elementType = listTypeV2.TypeArguments.ToArray()[0];
      sequenceType = SequenceType.MUTABLE_LIST;
      return true;
    }

    if (symbol.Implements(typeof(IReadOnlyList<>),
                          out var readonlyListTypeV2)) {
      elementType = readonlyListTypeV2.TypeArguments.ToArray()[0];
      sequenceType = SequenceType.READ_ONLY_LIST;
      return true;
    }

    elementType = default;
    sequenceType = default;
    return false;
  }
}