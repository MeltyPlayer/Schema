using System;
using System.Collections.Concurrent;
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
    public bool HasAttribute<TAttribute>() where TAttribute : Attribute {
      var attrs = this.attributes_;
      for (var i = 0; i < attrs.Length; ++i) {
        if (attrs[i] is TAttribute) {
          return true;
        }
      }
      return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute {
      var attrs = this.attributes_;
      for (var i = 0; i < attrs.Length; ++i) {
        if (attrs[i] is TAttribute typed) {
          return typed;
        }
      }
      return null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetAttribute<TAttribute>(out TAttribute attribute)
        where TAttribute : Attribute {
      var attrs = this.attributes_;
      for (var i = 0; i < attrs.Length; ++i) {
        if (attrs[i] is TAttribute typed) {
          attribute = typed;
          return true;
        }
      }
      attribute = null!;
      return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IEnumerable<TAttribute> GetAttributes<TAttribute>()
        where TAttribute : Attribute
      => this.attributes_.IsEmpty
          ? Array.Empty<TAttribute>()
          : this.GetAttributesSlow_<TAttribute>();

    private IEnumerable<TAttribute> GetAttributesSlow_<TAttribute>()
        where TAttribute : Attribute {
      var attrs = this.attributes_;
      for (var i = 0; i < attrs.Length; ++i) {
        if (attrs[i] is TAttribute typed) {
          yield return typed;
        }
      }
    }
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

  private static readonly ConcurrentDictionary<string, Type?>
      ATTRIBUTE_TYPES_BY_FULL_NAME_ = new(StringComparer.Ordinal);

  public static bool TryToGetType(INamedTypeSymbol? attributeClass,
                                  out Type attributeType) {
    attributeType = default!;

    // Only schema attributes are relevant, everything else is skipped.
    if (attributeClass?.ContainingAssembly?.Name != ATTRIBUTE_ASSEMBLY_NAME_) {
      return false;
    }

    // SwitchCaseAttribute, SwitchCaseRangeAttribute, SwitchDefaultAttribute, ProvideToContextAttribute,
    // StreamTransformAttribute, and BinaryConverterAttribute take a Type argument or generic type parameter
    // and are bound directly from AttributeData instead of runtime reflection.
    if (attributeClass.IsType<SwitchCaseAttribute>() ||
        attributeClass.IsType<SwitchCaseRangeAttribute>() ||
        attributeClass.IsType<SwitchDefaultAttribute>() ||
        attributeClass.IsType<ProvideToContextAttribute>() ||
        attributeClass.IsType<InjectFromContextAttribute>() ||
        attributeClass.IsType<WDeferToAttribute>() ||
        attributeClass.IsType<WEmitDeferredAtAttribute>() ||
        attributeClass.IsType<WEmitDeferredAtEndAttribute>() ||
        attributeClass.IsAttribute<StreamTransformAttribute>() ||
        attributeClass.IsType<SelectStreamTransformAttribute>() ||
        attributeClass.IsAttribute<BinaryConverterAttribute>()) {
      return false;
    }

    var fullName =
        $"{attributeClass.GetFullyQualifiedNamespace()}.{attributeClass.Name}";
    var type = ATTRIBUTE_TYPES_BY_FULL_NAME_.GetOrAdd(
        fullName,
        static key => {
          var resolved = ATTRIBUTE_ASSEMBLY_.GetType(key);
          return resolved != null && typeof(Attribute).IsAssignableFrom(resolved)
              ? resolved
              : null;
        });
    if (type == null) {
      return false;
    }

    attributeType = type;
    return true;
  }
}