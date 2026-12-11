using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;

using schema.util.diagnostics;


namespace schema.util.symbols;

public interface IBetterSymbol : IDiagnosticReporter {
  ISymbol Symbol { get; }
  string Name { get; }
  BetterSymbolCache SymbolCache { get; }

  public IBetterSymbol<INamedTypeSymbol> GetContainingType();
  public IBetterSymbol GetMember(ISymbol memberName);

  // Attributes
  bool HasAttribute<TAttribute>() where TAttribute : Attribute;
  TAttribute? GetAttribute<TAttribute>() where TAttribute : Attribute;
  bool TryGetAttribute<TAttribute>(out TAttribute attribute) where TAttribute : Attribute;

  IEnumerable<TAttribute> GetAttributes<TAttribute>()
      where TAttribute : Attribute;
}

public interface IBetterSymbol<out TSymbol> : IBetterSymbol
    where TSymbol : ISymbol {
  TSymbol TypedSymbol { get; }
}