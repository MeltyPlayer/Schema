using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.asserts;
using schema.util.symbols;


namespace schema.binary;

public static class BinarySchemaSymbolUtil {
  public static bool IsAtLeastAsBinaryConvertibleAs(this ISymbol symbol,
                                                    ITypeSymbol other)
    => (symbol is ITypeSymbol typeSymbol && typeSymbol.IsKnownStruct(out _)) ||
       (
           (!other.IsBinaryDeserializable() || symbol.IsBinaryDeserializable()) &&
           (!other.IsBinarySerializable() || symbol.IsBinarySerializable()));

  public static bool IsBinarySerializable(this ISymbol symbol)
    => symbol.Implements<IBinarySerializable>();

  public static bool IsBinaryInstanceDeserializable(this ISymbol symbol)
    => symbol.Implements<IBinaryDeserializable>();

  public static bool IsBinaryDeserializable(this ISymbol symbol)
    => symbol.Implements<IBinaryDeserializable>() ||
       symbol.ImplementsGenericBinaryDeserializable();

  public static bool ImplementsGenericBinaryDeserializable(
      this ISymbol symbol) {
    if (symbol is ITypeParameterSymbol typeParam) {
      return typeParam.ConstraintTypes.Any(ImplementsGenericBinaryDeserializable);
    }

    if (symbol is not ITypeSymbol typeSymbol) {
      return false;
    }

    if (IsGenericBinaryDeserializableInterface_(typeSymbol)) {
      return true;
    }

    foreach (var iface in typeSymbol.AllInterfaces) {
      if (IsGenericBinaryDeserializableInterface_(iface)) {
        return true;
      }
    }

    return false;
  }

  private static bool IsGenericBinaryDeserializableInterface_(ITypeSymbol symbol)
    => symbol is INamedTypeSymbol {
           IsGenericType: true,
           TypeArguments.Length: 1,
           Name: "IBinaryDeserializable" or "IBinaryConvertible",
       } named &&
       named.GetFullyQualifiedNamespace() == "schema.binary";

  public static bool IsChild(this ISymbol symbol, out INamedTypeSymbol parent) {
    if (symbol.Implements(typeof(IChildOf<>), out var matchingType)) {
      parent = Asserts.AsA<INamedTypeSymbol>(
          matchingType.TypeArguments.First());
      return true;
    }

    parent = default;
    return false;
  }

  public static bool IsIndexed(this ISymbol symbol)
    => symbol.Implements<IIndexed>();

  public static bool IsSkippedSchemaMember(
      this ISymbol symbol,
      INamedTypeSymbol? ownerType = null)
    => symbol.HasAttribute<IgnoreAttribute>() ||
       symbol.HasAttribute<InjectFromContextAttribute>() ||
       symbol.HasAttribute<SwitchTagAttribute>() ||
       (ownerType != null &&
        ((symbol.Name == nameof(IChildOf<IBinaryConvertible>.Parent) &&
          ownerType.IsChild(out _)) ||
         (symbol.Name == nameof(IIndexed.Index) &&
          ownerType.IsIndexed())));
}