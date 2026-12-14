using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;

using schema.util.diagnostics;


namespace schema.util.symbols;

public sealed class BetterSymbolCache {
  private static readonly ConditionalWeakTable<Compilation, BetterSymbolCache>
      CACHE_BY_COMPILATION_ = new();

  private readonly Dictionary<ISymbol, ImmutableArray<System.Attribute>>
      attributesBySymbol_ = new(SymbolEqualityComparer.Default);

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
      var members = betterSymbol.TypedSymbol is INamedTypeSymbol namedTypeSymbol
          ? namedTypeSymbol.GetInstanceMembers()
                           .Where(m => m.Name == normalizedName)
          : betterSymbol.TypedSymbol.GetMembers(normalizedName);
      var target = members.LastOrDefault();
      if (target == null) {
        memberSymbol = null!;
        return false;
      }

      memberSymbol = betterSymbol.GetMember(target);
      return true;
    }

    public IBetterSymbol GetMember(string childName) {
      var normalizedName = childName.TrimStart('@');
      var members = betterSymbol.TypedSymbol is INamedTypeSymbol namedTypeSymbol
          ? namedTypeSymbol.GetInstanceMembers()
                           .Where(m => m.Name == normalizedName)
          : betterSymbol.TypedSymbol.GetMembers(normalizedName);
      return betterSymbol.GetMember(members.Last());
    }
  }
}