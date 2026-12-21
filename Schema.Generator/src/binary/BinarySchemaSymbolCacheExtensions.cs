using System.Collections.Generic;
using System.Runtime.CompilerServices;

using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary;

internal sealed class BinarySchemaSymbolCache(Compilation? compilation) {
  private readonly Dictionary<INamedTypeSymbol, IBinarySchemaContainer>
      parsedContainersBySymbol_ = new(SymbolEqualityComparer.Default);
  private readonly Dictionary<INamedTypeSymbol, (bool HasSize, int Size)>
      containerSizesBySymbol_ = new(SymbolEqualityComparer.Default);

  public INamedTypeSymbol? BinaryConvertibleTypeSymbol { get; } =
    compilation?.GetTypeByMetadataName("schema.binary.IBinaryConvertible");
  public INamedTypeSymbol? BinarySerializableTypeSymbol { get; } =
    compilation?.GetTypeByMetadataName("schema.binary.IBinarySerializable");
  public INamedTypeSymbol? BinaryDeserializableTypeSymbol { get; } =
    compilation?.GetTypeByMetadataName("schema.binary.IBinaryDeserializable");

  public IBinarySchemaContainer GetOrParseContainer(
      BetterSymbolCache symbolCache,
      INamedTypeSymbol symbol,
      IBinarySchemaContainerParser parser) {
    lock (this.parsedContainersBySymbol_) {
      if (this.parsedContainersBySymbol_.TryGetValue(symbol, out var cached)) {
        return cached;
      }
    }

    var parsed = parser.ParseContainer(symbolCache.FromType(symbol));
    lock (this.parsedContainersBySymbol_) {
      if (!this.parsedContainersBySymbol_.ContainsKey(symbol)) {
        this.parsedContainersBySymbol_[symbol] = parsed;
      }
      return parsed;
    }
  }

  public bool TryGetCachedContainerSize(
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

  public void CacheContainerSize(
      INamedTypeSymbol symbol,
      bool hasSize,
      int size) {
    lock (this.containerSizesBySymbol_) {
      this.containerSizesBySymbol_[symbol] = (hasSize, size);
    }
  }
}

internal static class BinarySchemaSymbolCacheExtensions {
  private static readonly ConditionalWeakTable<BetterSymbolCache, BinarySchemaSymbolCache>
      CACHE_BY_SYMBOL_CACHE_ = new();

  private static BinarySchemaSymbolCache GetBinaryCache_(
      this BetterSymbolCache symbolCache)
    => CACHE_BY_SYMBOL_CACHE_.GetValue(
        symbolCache,
        static sc => new BinarySchemaSymbolCache(sc.Compilation));

  public static INamedTypeSymbol? GetBinaryConvertibleTypeSymbol(
      this BetterSymbolCache symbolCache)
    => symbolCache.GetBinaryCache_().BinaryConvertibleTypeSymbol;

  public static INamedTypeSymbol? GetBinarySerializableTypeSymbol(
      this BetterSymbolCache symbolCache)
    => symbolCache.GetBinaryCache_().BinarySerializableTypeSymbol;

  public static INamedTypeSymbol? GetBinaryDeserializableTypeSymbol(
      this BetterSymbolCache symbolCache)
    => symbolCache.GetBinaryCache_().BinaryDeserializableTypeSymbol;

  public static IBinarySchemaContainer GetOrParseContainer(
      this BetterSymbolCache symbolCache,
      INamedTypeSymbol symbol,
      IBinarySchemaContainerParser parser)
    => symbolCache.GetBinaryCache_()
                  .GetOrParseContainer(symbolCache, symbol, parser);

  public static bool TryGetCachedContainerSize(
      this BetterSymbolCache symbolCache,
      INamedTypeSymbol symbol,
      out bool hasSize,
      out int size)
    => symbolCache.GetBinaryCache_()
                  .TryGetCachedContainerSize(symbol, out hasSize, out size);

  public static void CacheContainerSize(
      this BetterSymbolCache symbolCache,
      INamedTypeSymbol symbol,
      bool hasSize,
      int size)
    => symbolCache.GetBinaryCache_()
                  .CacheContainerSize(symbol, hasSize, size);
}

