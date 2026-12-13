using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;

using schema.binary;
using schema.binary.attributes;


namespace schema.util.symbols;

public static partial class BetterSymbol {
  private partial class BetterSymbolImpl {
    private readonly ImmutableArray<Attribute> attributes_;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool HasAttribute<TAttribute>() where TAttribute : Attribute
      => this.GetAttributes<TAttribute>().Any();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute
      => this.GetAttributes<TAttribute>()
             .FirstOrDefault();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetAttribute<TAttribute>(out TAttribute attribute)
        where TAttribute : Attribute {
      attribute = this.GetAttribute<TAttribute>()!;
      return attribute != null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IEnumerable<TAttribute> GetAttributes<TAttribute>()
        where TAttribute : Attribute
      => this.attributes_.OfType<TAttribute>();
  }
}

/// <summary>
///   Maps attribute symbols from the user's compilation to the matching
///   schema attribute types that the generator can instantiate.
/// </summary>
internal static class SchemaAttributeTypes {
  private static readonly Assembly ATTRIBUTE_ASSEMBLY_ =
      typeof(BinarySchemaAttribute).Assembly;

  private static readonly string ATTRIBUTE_ASSEMBLY_NAME_ =
      ATTRIBUTE_ASSEMBLY_.GetName().Name;

  public static bool TryToGetType(INamedTypeSymbol? attributeClass,
                                  out Type attributeType) {
    attributeType = default!;

    // Only schema attributes are relevant, everything else is skipped.
    if (attributeClass?.ContainingAssembly?.Name != ATTRIBUTE_ASSEMBLY_NAME_) {
      return false;
    }

    // SwitchCaseAttribute, SwitchDefaultAttribute, ProvideToContextAttribute, TransformAttribute, and
    // BinaryConverterAttribute take a Type argument or generic type parameter and are bound directly from AttributeData
    // instead of runtime reflection.
    if (attributeClass.IsType<SwitchCaseAttribute>() ||
        attributeClass.IsType<SwitchDefaultAttribute>() ||
        attributeClass.IsType<ProvideToContextAttribute>() ||
        attributeClass.IsAttribute<TransformAttribute>() ||
        attributeClass.IsAttribute<BinaryConverterAttribute>()) {
      return false;
    }

    var type = ATTRIBUTE_ASSEMBLY_.GetType(
        $"{attributeClass.GetFullyQualifiedNamespace()}.{attributeClass.Name}");
    if (type == null || !typeof(Attribute).IsAssignableFrom(type)) {
      return false;
    }

    attributeType = type;
    return true;
  }
}