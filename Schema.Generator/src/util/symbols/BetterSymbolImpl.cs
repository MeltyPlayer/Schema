using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

using schema.util.diagnostics;


namespace schema.util.symbols;

public sealed class BetterSymbolCache {
  private readonly Dictionary<ISymbol, IBetterSymbol> cacheBySymbol_ =
      new(SymbolEqualityComparer.Default);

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

  public IBetterSymbol<INamedTypeSymbol> FromType(
      INamedTypeSymbol symbol,
      SyntaxNodeAnalysisContext? context = null) {
    lock (this.cacheBySymbol_) {
      if (this.cacheBySymbol_.TryGetValue(symbol, out var betterSymbol)) {
        return (betterSymbol as IBetterSymbol<INamedTypeSymbol>)!;
      }

      return BetterSymbol.CreateType_(this, symbol, context);
    }
  }

  public IBetterSymbol<INamedTypeSymbol> FromType(
      INamedTypeSymbol symbol,
      IDiagnosticReporter diagnosticReporter) {
    lock (this.cacheBySymbol_) {
      if (this.cacheBySymbol_.TryGetValue(symbol, out var betterSymbol)) {
        return (betterSymbol as IBetterSymbol<INamedTypeSymbol>)!;
      }

      return BetterSymbol.CreateType_(this, symbol, diagnosticReporter);
    }
  }

  public IBetterSymbol FromMember(
      ISymbol symbol,
      IDiagnosticReporter diagnosticReporter) {
    lock (this.cacheBySymbol_) {
      if (this.cacheBySymbol_.TryGetValue(symbol, out var betterSymbol)) {
        return betterSymbol;
      }

      return BetterSymbol.CreateMember_(this, symbol, diagnosticReporter);
    }
  }

  internal void Register(ISymbol symbol, IBetterSymbol betterSymbol)
    => this.cacheBySymbol_[symbol] = betterSymbol;
}

public static partial class BetterSymbol {
  internal static IBetterSymbol<INamedTypeSymbol> CreateType_(
      BetterSymbolCache cache,
      INamedTypeSymbol symbol,
      SyntaxNodeAnalysisContext? context = null)
    => new BetterSymbolImpl<INamedTypeSymbol>(cache, symbol, context);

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
    public BetterSymbolImpl(BetterSymbolCache cache,
                            ISymbol symbol,
                            SyntaxNodeAnalysisContext? context = null) : this(
        cache,
        symbol,
        new DiagnosticReporter(symbol, context)) { }

    public BetterSymbolImpl(BetterSymbolCache cache,
                            ISymbol symbol,
                            IDiagnosticReporter diagnosticReporter) {
      this.SymbolCache = cache;
      this.Symbol = symbol;
      this.diagnosticReporter_ = diagnosticReporter;

      cache.Register(symbol, this);

      this.InitAttributes_();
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
    public BetterSymbolImpl(
        BetterSymbolCache cache,
        TSymbol symbol,
        SyntaxNodeAnalysisContext? context = null) : base(
        cache,
        symbol,
        context) {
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