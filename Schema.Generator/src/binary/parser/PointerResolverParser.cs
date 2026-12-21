using System.Collections.Generic;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.parser;

internal static class PointerResolverParser {
  public static void TryParse(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol,
      string? rawResolverPath,
      IntegerType? preferredAddressIntType,
      out IChain<IAccessChainNode>? resolverChain,
      out string? resolverAddressTypeQualifiedName) {
    resolverChain = null;
    resolverAddressTypeQualifiedName = null;
    if (string.IsNullOrWhiteSpace(rawResolverPath)) {
      return;
    }

    if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
            memberBetterSymbol,
            containerBetterSymbol,
            rawResolverPath!,
            memberBetterSymbol.Name,
            assertOrder: false,
            assertAllUseSchema: false,
            out resolverChain)) {
      return;
    }

    if (!MemberPathResolver.TryResolveMemberPath(
            memberBetterSymbol,
            rawResolverPath!,
            out var resolverMemberSymbol,
            out _)) {
      return;
    }

    var targetTypeSymbol = resolverMemberSymbol.Symbol switch {
        IFieldSymbol f    => f.Type,
        IPropertySymbol p => p.Type,
        _                 => null,
    };
    if (targetTypeSymbol != null) {
      resolverAddressTypeQualifiedName = TryFindResolverAddressType_(
          targetTypeSymbol,
          containerBetterSymbol.TypedSymbol,
          preferredAddressIntType);
    }
  }

  private static string? TryFindResolverAddressType_(
      ITypeSymbol typeSymbol,
      INamedTypeSymbol containerTypeSymbol,
      IntegerType? preferredAddressIntType) {
    var candidates = new List<INamedTypeSymbol>();
    if (IsPointerResolverInterface_(typeSymbol)) {
      candidates.Add((INamedTypeSymbol) typeSymbol);
    }
    foreach (var iface in typeSymbol.AllInterfaces) {
      if (IsPointerResolverInterface_(iface)) {
        candidates.Add(iface);
      }
    }

    if (candidates.Count == 0) {
      return null;
    }

    var best = candidates[0];
    if (candidates.Count > 1 &&
        preferredAddressIntType is { } preferred &&
        preferred != IntegerType.Undefined) {
      foreach (var candidate in candidates) {
        if (WireTypeSymbolConverter.TryToIntegerType(
                candidate.TypeArguments[0],
                out var candidateIntType) &&
            candidateIntType == preferred) {
          best = candidate;
          break;
        }
      }
    }

    return best.TypeArguments[0] is INamedTypeSymbol namedArg
        ? containerTypeSymbol.GetQualifiedNameFromCurrentSymbol(namedArg)
        : best.TypeArguments[0].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
  }

  private static bool IsPointerResolverInterface_(ITypeSymbol typeSymbol)
    => typeSymbol is INamedTypeSymbol {
           Name: "ISchemaPointerResolver",
           TypeArguments.Length: 1
       } named &&
       named.ContainingNamespace.ToDisplayString() == "schema.binary";
}

