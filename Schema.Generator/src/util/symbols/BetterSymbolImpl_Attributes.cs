using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;

using schema.binary;
using schema.binary.attributes;
using schema.util.asserts;


namespace schema.util.symbols;

public static partial class BetterSymbol {
  private partial class BetterSymbolImpl {
    private ImmutableArray<(Attribute Attribute, object? Binding)> attributes_;

    private void InitAttributes_() {
      var resolver = new Lazy<MemberReferenceResolver>(
          () => new MemberReferenceResolver(this,
                                            this.GetContainingType()!,
                                            this.Symbol.Name));

      var attributes =
          ImmutableArray.CreateBuilder<(Attribute, object?)>();
      foreach (var attributeData in this.Symbol.GetAttributes()) {
        if (!SchemaAttributeTypes.TryToGetType(attributeData.AttributeClass,
                                               out var attributeType)) {
          continue;
        }

        var attribute = attributeData.Instantiate(attributeType, this.Symbol);
        var binding = AttributeBinderManager.Bind(attribute, () => resolver.Value);
        attributes.Add((attribute, binding));
      }

      this.attributes_ = attributes.ToImmutable();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool HasAttribute<TAttribute>() where TAttribute : Attribute
      => this.GetAttributes<TAttribute>().Any();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute
      => this.GetAttributes<TAttribute>()
             .SingleOrDefault();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetAttribute<TAttribute>(out TAttribute attribute)
        where TAttribute : Attribute {
      attribute = this.GetAttribute<TAttribute>()!;
      return attribute != null;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IEnumerable<TAttribute> GetAttributes<TAttribute>()
        where TAttribute : Attribute
      => this.attributes_
             .Select(entry => entry.Attribute)
             .OfType<TAttribute>();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public TBinding? GetBoundAttribute<TAttribute, TBinding>()
        where TAttribute : Attribute
        where TBinding : class
      => this.GetBoundAttributes<TAttribute, TBinding>()
             .SingleOrDefault();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IEnumerable<TBinding> GetBoundAttributes<TAttribute, TBinding>()
        where TAttribute : Attribute
        where TBinding : class
      => this.attributes_
             .Where(entry => entry.Attribute is TAttribute)
             .Select(entry => Asserts.AsA<TBinding>(entry.Binding));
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

    // UnionCaseAttribute and ProvideAttribute take a Type constructor argument which Roslyn
    // represents as ITypeSymbol; they are bound directly from AttributeData instead of runtime reflection.
    if (attributeClass.IsType<UnionCaseAttribute>() ||
        attributeClass.IsType<ProvideAttribute>()) {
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