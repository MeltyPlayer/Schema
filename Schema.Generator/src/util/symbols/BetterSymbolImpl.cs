using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;

using schema.binary;
using schema.util.diagnostics;


namespace schema.util.symbols;

public sealed class BetterSymbolCache {
  private static readonly ConditionalWeakTable<Compilation, BetterSymbolCache>
      CACHE_BY_COMPILATION_ = new();

  private readonly Dictionary<ISymbol, ImmutableArray<System.Attribute>>
      attributesBySymbol_ = new(SymbolEqualityComparer.Default);
  private readonly Dictionary<INamedTypeSymbol, IBinarySchemaContainer>
      parsedContainersBySymbol_ = new(SymbolEqualityComparer.Default);
  private readonly Dictionary<INamedTypeSymbol, (bool HasSize, int Size)>
      containerSizesBySymbol_ = new(SymbolEqualityComparer.Default);

  public static BetterSymbolCache GetOrCreate(Compilation compilation)
    => CACHE_BY_COMPILATION_.GetValue(
        compilation,
        static c => new BetterSymbolCache(c));

  public BetterSymbolCache(Compilation? compilation = null) {
    this.Compilation = compilation;
    this.BinaryConvertibleTypeSymbol =
        compilation?.GetTypeByMetadataName("schema.binary.IBinaryConvertible");
    this.BinarySerializableTypeSymbol =
        compilation?.GetTypeByMetadataName(
            "schema.binary.IBinarySerializable");
    this.BinaryDeserializableTypeSymbol =
        compilation?.GetTypeByMetadataName(
            "schema.binary.IBinaryDeserializable");
  }

  public Compilation? Compilation { get; }
  public INamedTypeSymbol? BinaryConvertibleTypeSymbol { get; }
  public INamedTypeSymbol? BinarySerializableTypeSymbol { get; }
  public INamedTypeSymbol? BinaryDeserializableTypeSymbol { get; }

  internal ImmutableArray<System.Attribute> GetAttributes(ISymbol symbol) {
    lock (this.attributesBySymbol_) {
      if (this.attributesBySymbol_.TryGetValue(symbol, out var attributes)) {
        return attributes;
      }

      var builder = ImmutableArray.CreateBuilder<System.Attribute>();
      foreach (var attributeData in symbol.GetAttributes()) {
        if (!SchemaAttributeTypes.TryToGetType(attributeData.AttributeClass,
                                               out var attributeType)) {
          continue;
        }

        if (attributeData.Instantiate(attributeType, symbol) is { } instantiated) {
          builder.Add(instantiated);
        }
      }

      attributes = builder.ToImmutable();
      this.attributesBySymbol_[symbol] = attributes;
      return attributes;
    }
  }

  internal IBinarySchemaContainer GetOrParseContainer(
      INamedTypeSymbol symbol,
      IBinarySchemaContainerParser parser) {
    lock (this.parsedContainersBySymbol_) {
      if (this.parsedContainersBySymbol_.TryGetValue(symbol, out var cached)) {
        return cached;
      }
    }

    var parsed = parser.ParseContainer(this.FromType(symbol));
    lock (this.parsedContainersBySymbol_) {
      if (!this.parsedContainersBySymbol_.ContainsKey(symbol)) {
        this.parsedContainersBySymbol_[symbol] = parsed;
      }
      return parsed;
    }
  }

  internal bool TryGetCachedContainerSize(
      INamedTypeSymbol symbol,
      out bool hasSize,
      out int size) {
    lock (this.containerSizesBySymbol_) {
      if (this.containerSizesBySymbol_.TryGetValue(symbol, out var entry)) {
        hasSize = entry.HasSize;
        size = entry.Size;
        return true;
      }
    }

    hasSize = false;
    size = -1;
    return false;
  }

  internal void CacheContainerSize(
      INamedTypeSymbol symbol,
      bool hasSize,
      int size) {
    lock (this.containerSizesBySymbol_) {
      this.containerSizesBySymbol_[symbol] = (hasSize, size);
    }
  }

  public IBetterSymbol<INamedTypeSymbol> FromType(INamedTypeSymbol symbol)
    => BetterSymbol.CreateType_(this, symbol);

  public IBetterSymbol<INamedTypeSymbol> FromType(
      INamedTypeSymbol symbol,
      IDiagnosticReporter diagnosticReporter)
    => BetterSymbol.CreateType_(this, symbol, diagnosticReporter);

  public IBetterSymbol FromMember(
      ISymbol symbol,
      IDiagnosticReporter diagnosticReporter)
    => BetterSymbol.CreateMember_(this, symbol, diagnosticReporter);
}

public static partial class BetterSymbol {
  internal static IBetterSymbol<INamedTypeSymbol> CreateType_(
      BetterSymbolCache cache,
      INamedTypeSymbol symbol)
    => new BetterSymbolImpl<INamedTypeSymbol>(cache, symbol);

  internal static IBetterSymbol<INamedTypeSymbol> CreateType_(
      BetterSymbolCache cache,
      INamedTypeSymbol symbol,
      IDiagnosticReporter diagnosticReporter)
    => new BetterSymbolImpl<INamedTypeSymbol>(
        cache,
        symbol,
        diagnosticReporter);

  internal static IBetterSymbol CreateMember_(
      BetterSymbolCache cache,
      ISymbol symbol,
      IDiagnosticReporter diagnosticReporter)
    => new BetterSymbolImpl(cache, symbol, diagnosticReporter);


  private partial class BetterSymbolImpl : IBetterSymbol {
    public BetterSymbolImpl(BetterSymbolCache cache, ISymbol symbol)
        : this(cache, symbol, new DiagnosticReporter(symbol)) { }

    public BetterSymbolImpl(BetterSymbolCache cache,
                            ISymbol symbol,
                            IDiagnosticReporter diagnosticReporter) {
      this.SymbolCache = cache;
      this.Symbol = symbol;
      this.diagnosticReporter_ = diagnosticReporter;
      this.attributes_ = cache.GetAttributes(symbol);
    }

    public BetterSymbolCache SymbolCache { get; }
    public ISymbol Symbol { get; }
    public string Name => this.Symbol.Name;

    public IBetterSymbol<INamedTypeSymbol>? GetContainingType() {
      var containingType = this.Symbol.ContainingType;
      if (containingType == null) {
        return null;
      }

      return this.SymbolCache.FromType(
          containingType,
          this.diagnosticReporter_.GetSubReporter(containingType));
    }

    public IBetterSymbol GetMember(ISymbol member)
      => this.SymbolCache.FromMember(
          member,
          this.diagnosticReporter_.GetSubReporter(member));
  }

  private class BetterSymbolImpl<TSymbol>
      : BetterSymbolImpl,
        IBetterSymbol<TSymbol>
      where TSymbol : ISymbol {
    public BetterSymbolImpl(BetterSymbolCache cache, TSymbol symbol)
        : base(cache, symbol) {
      this.TypedSymbol = symbol;
    }

    public BetterSymbolImpl(
        BetterSymbolCache cache,
        TSymbol symbol,
        IDiagnosticReporter diagnosticReporter) : base(
        cache,
        symbol,
        diagnosticReporter) {
      this.TypedSymbol = symbol;
    }

    public TSymbol TypedSymbol { get; }
  }
}

public static class BetterSymbolExtensions {
  extension(IBetterSymbol<ITypeSymbol> betterSymbol) {
    public bool TryGetMember(string childName, out IBetterSymbol memberSymbol) {
      var normalizedName = childName.TrimStart('@');
      if (!TryResolveInstanceMember_(
              betterSymbol.TypedSymbol,
              normalizedName,
              out var target)) {
        memberSymbol = null!;
        return false;
      }

      memberSymbol = betterSymbol.GetMember(target);
      return true;
    }

    public IBetterSymbol GetMember(string childName) {
      var normalizedName = childName.TrimStart('@');
      if (!TryResolveInstanceMember_(
              betterSymbol.TypedSymbol,
              normalizedName,
              out var target)) {
        throw new InvalidOperationException(
            $"Sequence contains no elements matching member '{normalizedName}'.");
      }

      return betterSymbol.GetMember(target);
    }
  }

  private static bool TryResolveInstanceMember_(
      ITypeSymbol typeSymbol,
      string normalizedName,
      out ISymbol target) {
    if (typeSymbol is not INamedTypeSymbol containerSymbol) {
      var members = typeSymbol.GetMembers(normalizedName);
      for (var i = members.Length - 1; i >= 0; --i) {
        var member = members[i];
        if (IsEligibleInstanceMember_(member, null, null, isDeclaredOnContainer: true)) {
          target = member;
          return true;
        }
      }

      target = null!;
      return false;
    }

    if (containerSymbol.TypeKind == TypeKind.Interface) {
      if (TryFindInTypeMembers_(
              containerSymbol,
              containerSymbol,
              normalizedName,
              isDeclaredOnContainer: true,
              out target)) {
        return true;
      }

      var allIfaces = containerSymbol.AllInterfaces;
      for (var i = allIfaces.Length - 1; i >= 0; --i) {
        if (TryFindInTypeMembers_(
                allIfaces[i],
                containerSymbol,
                normalizedName,
                isDeclaredOnContainer: false,
                out target)) {
          return true;
        }
      }

      target = null!;
      return false;
    }

    for (var current = containerSymbol; current != null; current = current.BaseType) {
      var isDeclaredOnContainer = ReferenceEquals(current, containerSymbol) ||
                                  SymbolEqualityComparer.Default.Equals(
                                      current,
                                      containerSymbol);
      if (TryFindInTypeMembers_(
              current,
              containerSymbol,
              normalizedName,
              isDeclaredOnContainer,
              out target)) {
        return true;
      }
    }

    target = null!;
    return false;
  }

  private static bool TryFindInTypeMembers_(
      INamedTypeSymbol currentSymbol,
      INamedTypeSymbol containerSymbol,
      string normalizedName,
      bool isDeclaredOnContainer,
      out ISymbol target) {
    var members = currentSymbol.GetMembers(normalizedName);
    for (var i = members.Length - 1; i >= 0; --i) {
      var member = members[i];
      if (IsEligibleInstanceMember_(
              member,
              containerSymbol,
              currentSymbol,
              isDeclaredOnContainer)) {
        target = member;
        return true;
      }
    }

    target = null!;
    return false;
  }

  private static bool IsEligibleInstanceMember_(
      ISymbol memberSymbol,
      INamedTypeSymbol? containerSymbol,
      INamedTypeSymbol? declaringSymbol,
      bool isDeclaredOnContainer) {
    if (memberSymbol.IsStatic) {
      return false;
    }

    if (memberSymbol.Name.Contains("k__BackingField") ||
        memberSymbol is IEventSymbol ||
        memberSymbol is IFieldSymbol { AssociatedSymbol: IEventSymbol }) {
      return false;
    }

    if (memberSymbol is IPropertySymbol {
            ExplicitInterfaceImplementations.Length: > 0
        } ||
        memberSymbol is IMethodSymbol {
            ExplicitInterfaceImplementations.Length: > 0
        }) {
      return false;
    }

    if (!isDeclaredOnContainer &&
        containerSymbol != null &&
        declaringSymbol != null) {
      if (memberSymbol.DeclaredAccessibility == Accessibility.Private) {
        return false;
      }

      if (!SymbolEqualityComparer.Default.Equals(
              declaringSymbol.ContainingAssembly,
              containerSymbol.ContainingAssembly) &&
          memberSymbol.DeclaredAccessibility is Accessibility.Internal
                                             or Accessibility.ProtectedAndInternal) {
        return false;
      }
    }

    return true;
  }
}