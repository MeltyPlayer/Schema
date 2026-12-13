using Microsoft.CodeAnalysis;


namespace schema.binary;

internal static class WireTypeSymbolConverter {
  public static bool TryGetTypeArgumentOrTypeof(
      AttributeData attrData,
      out ITypeSymbol? typeSymbol) {
    if (attrData.AttributeClass is {
            IsGenericType: true,
            TypeArguments.Length: 1
        }) {
      typeSymbol = attrData.AttributeClass.TypeArguments[0];
      return true;
    }

    if (attrData.ConstructorArguments.Length > 0 &&
        attrData.ConstructorArguments[0].Kind == TypedConstantKind.Type) {
      typeSymbol = attrData.ConstructorArguments[0].Value as ITypeSymbol;
      return true;
    }

    typeSymbol = null;
    return false;
  }

  public static bool TryToIntegerType(
      ITypeSymbol? symbol,
      out IntegerType integerType) {
    if (symbol == null) {
      integerType = IntegerType.Undefined;
      return false;
    }

    switch (symbol.SpecialType) {
      case SpecialType.System_SByte:
        integerType = IntegerType.SByte;
        return true;
      case SpecialType.System_Byte:
        integerType = IntegerType.Byte;
        return true;
      case SpecialType.System_Int16:
        integerType = IntegerType.Int16;
        return true;
      case SpecialType.System_UInt16:
        integerType = IntegerType.UInt16;
        return true;
      case SpecialType.System_Int32:
        integerType = IntegerType.Int32;
        return true;
      case SpecialType.System_UInt32:
        integerType = IntegerType.UInt32;
        return true;
      case SpecialType.System_Int64:
        integerType = IntegerType.Int64;
        return true;
      case SpecialType.System_UInt64:
        integerType = IntegerType.UInt64;
        return true;
      default:
        integerType = IntegerType.Undefined;
        return false;
    }
  }

  public static bool TryToNumberType(
      ITypeSymbol? symbol,
      out NumberType numberType) {
    if (TryToIntegerType(symbol, out var integerType)) {
      numberType = integerType.AsNumberType();
      return true;
    }

    if (symbol == null) {
      numberType = NumberType.Undefined;
      return false;
    }

    if (symbol.SpecialType == SpecialType.System_Single) {
      numberType = NumberType.Single;
      return true;
    }

    if (symbol.SpecialType == SpecialType.System_Double) {
      numberType = NumberType.Double;
      return true;
    }

    if (symbol is {
            Name: "Half",
            ContainingNamespace: {
                Name: "System",
                ContainingNamespace.IsGlobalNamespace: true
            }
        }) {
      numberType = NumberType.Half;
      return true;
    }

    numberType = NumberType.Undefined;
    return false;
  }
}

