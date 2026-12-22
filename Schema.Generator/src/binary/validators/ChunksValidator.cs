using System.Collections.Generic;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class ChunksValidator : IContainerValidator, IValueMemberValidator {
  public static readonly Rule CHUNK_CASE_REQUIRES_CHUNKS_RULE
      = new(
          $"{nameof(ChunkCaseAttribute)} requires {nameof(ChunksAttribute)} on container",
          $"Member '{{0}}' uses {nameof(ChunkCaseAttribute)}, but its containing type does not have {nameof(ChunksAttribute)}.");

  public static readonly Rule ICHUNKS_REQUIRES_CHUNKS_ATTRIBUTE_RULE
      = new(
          $"{nameof(IChunks)} requires {nameof(ChunksAttribute)} on container",
          $"Container '{{0}}' implements {nameof(IChunks)}, which requires [{nameof(ChunksAttribute)}].");

  public static readonly Rule CHUNKS_INVALID_TAG_TYPE_RULE
      = new(
          $"Invalid {nameof(ChunksAttribute)} tag type",
          $"Container '{{0}}' specifies an unsupported or Undefined tag type on {nameof(ChunksAttribute)}.");

  public static readonly Rule CHUNKS_INVALID_END_TAG_RULE
      = new(
          $"Invalid {nameof(ChunksAttribute)} EndTag",
          $"Container '{{0}}' specifies an EndTag on {nameof(ChunksAttribute)} whose type or range does not match the chunk tag type.");

  public static readonly Rule CHUNKS_END_TAG_COLLIDES_WITH_CASE_RULE
      = new(
          $"{nameof(ChunksAttribute)} EndTag conflicts with {nameof(ChunkCaseAttribute)}",
          $"Container '{{0}}' specifies an EndTag that is already used by a [{nameof(ChunkCaseAttribute)}] member.");

  public static readonly Rule CHUNKS_NON_CONTIGUOUS_MEMBERS_RULE
      = new(
          $"{nameof(ChunkCaseAttribute)} members must be trailing",
          $"Container '{{0}}' has non-chunk members serialized after [{nameof(ChunkCaseAttribute)}] members.");

  public static readonly Rule CHUNKS_DUPLICATE_TAG_RULE
      = new(
          $"Duplicate {nameof(ChunkCaseAttribute)} tag in container",
          $"Container '{{0}}' defines multiple members with the same {nameof(ChunkCaseAttribute)} tag.");

  public static readonly Rule CHUNK_CASE_INVALID_TAG_RULE
      = new(
          $"Invalid {nameof(ChunkCaseAttribute)} tag value",
          $"Member '{{0}}' has a {nameof(ChunkCaseAttribute)} tag whose type or range does not match the container's {nameof(ChunksAttribute)} tag type.");

  public static readonly Rule CHUNK_CASE_UNSUPPORTED_MEMBER_TYPE_RULE
      = new(
          $"Unsupported {nameof(ChunkCaseAttribute)} member type",
          $"Member '{{0}}' uses {nameof(ChunkCaseAttribute)} with an unsupported member type. Use a singleton type (T?) or IReadOnlyList<T> / List<T>.");

  public static readonly Rule CHUNKS_DUPLICATE_ICHUNKS_INTERFACE_RULE
      = new(
          $"Duplicate {nameof(IChunks)}<TTag, TValueBase> interfaces",
          $"Container '{{0}}' declares multiple {nameof(IChunks)}<TTag, TValueBase> interfaces.");

  public static readonly Rule CHUNKS_INTERFACE_TAG_MISMATCH_RULE
      = new(
          $"{nameof(IChunks)}<TTag, TValueBase> tag type mismatch",
          $"Container '{{0}}' implements {nameof(IChunks)} with a TTag argument that does not match [{nameof(ChunksAttribute)}].");

  public static readonly Rule CHUNKS_INVALID_VALUE_TYPE_RULE
      = new(
          $"Invalid {nameof(ChunksAttribute.ValueType)} on chunk container",
          $"Container '{{0}}' specifies an unsupported, inaccessible, or conflicting chunk base value type.");

  public static readonly Rule CHUNK_MEMBER_MUST_BE_PARTIAL_READONLY_RULE
      = new(
          $"Ordered chunk member must be a getter-only partial property",
          $"Member '{{0}}' belongs to an ordered [{nameof(ChunksAttribute)}] container and must be a getter-only partial property (no set, init, required, or field).");

  public static readonly Rule CHUNK_SINGLETON_MUST_BE_NULLABLE_RULE
      = new(
          $"Ordered singleton chunk property must be nullable",
          $"Singleton chunk member '{{0}}' belongs to an ordered [{nameof(ChunksAttribute)}] container and must have a nullable type (T?).");

  public static readonly Rule CHUNK_REPEATABLE_MUST_BE_IREADONLYLIST_RULE
      = new(
          $"Ordered repeatable chunk property must use IReadOnlyList<T>",
          $"Repeatable chunk member '{{0}}' belongs to an ordered [{nameof(ChunksAttribute)}] container and must be declared as IReadOnlyList<T>.");

  public static readonly Rule CHUNK_NAME_COLLIDES_WITH_CHUNKS_PROPERTY_RULE
      = new(
          $"Chunk member cannot be named '{nameof(IChunks.Chunks)}'",
          $"Member '{{0}}' conflicts with the generated {nameof(IChunks.Chunks)} property.");

  public static readonly Rule CHUNK_VALUE_INCOMPATIBLE_WITH_VALUE_BASE_RULE
      = new(
          $"Chunk payload type is not assignable to container chunk value type",
          $"Member '{{0}}' has a payload type that is not implicitly convertible to the container's chunk value base type.");

  public static readonly Rule CHUNKS_MULTIPLE_DEFAULTS_RULE
      = new(
          $"Multiple {nameof(ChunkDefaultAttribute)} members in container",
          $"Container '{{0}}' declares more than one [{nameof(ChunkDefaultAttribute)}] member.");

  public static readonly Rule CHUNK_CANNOT_COMBINE_CASE_AND_DEFAULT_RULE
      = new(
          $"Cannot combine {nameof(ChunkCaseAttribute)} and {nameof(ChunkDefaultAttribute)}",
          $"Member '{{0}}' cannot combine [{nameof(ChunkCaseAttribute)}] and [{nameof(ChunkDefaultAttribute)}].");

  public static readonly Rule CHUNK_DEFAULT_REQUIRES_SIZE_TYPE_RULE
      = new(
          $"{nameof(ChunkDefaultAttribute)} requires {nameof(ChunksAttribute.SizeType)}",
          $"Member '{{0}}' uses [{nameof(ChunkDefaultAttribute)}], which requires {nameof(ChunksAttribute)}.{nameof(ChunksAttribute.SizeType)} != IntegerType.Undefined.");

  public static readonly Rule CHUNK_BYTE_ARRAY_REQUIRES_SIZE_TYPE_RULE
      = new(
          $"Raw byte[] chunk payload requires {nameof(ChunksAttribute.SizeType)}",
          $"Member '{{0}}' uses raw byte[] chunk storage, which requires {nameof(ChunksAttribute)}.{nameof(ChunksAttribute.SizeType)} != IntegerType.Undefined.");

  public static readonly Rule CHUNK_ENTRY_ONLY_VALID_ON_DEFAULT_RULE
      = new(
          $"{nameof(ChunkEntry<int, int>)} is only valid on {nameof(ChunkDefaultAttribute)}",
          $"Member '{{0}}' uses ChunkEntry<TTag, byte[]>, which is only valid with [{nameof(ChunkDefaultAttribute)}] and matching container TTag.");

  public static readonly Rule CHUNKS_REVERSE_BYTES_REQUIRES_FIXED_STRING_TAG_RULE
      = new(
          $"{nameof(ChunksAttribute)}.{nameof(ChunksAttribute.ReverseBytes)} requires fixed-length string tags",
          $"Container '{{0}}' sets {nameof(ChunksAttribute.ReverseBytes)} = true, which requires string tags with {nameof(ChunksAttribute.TagCharCount)} > 0.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    if (!containerSymbol.HasAttribute<ChunksAttribute>() &&
        ChunksParser.HasIChunksInterface(containerSymbol.TypedSymbol)) {
      containerSymbol.Report(ICHUNKS_REQUIRES_CHUNKS_ATTRIBUTE_RULE);
    }
  }

  public static void ValidateContainer(
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      ChunksModel? chunks,
      IReadOnlyList<(ISchemaMember Member, IBetterSymbol BetterSymbol, parser.ITypeInfo? TypeInfo, BoundMemberAttributes? BoundAttributes)>? membersWithSymbols = null) {
    if (chunks == null) {
      return;
    }

    if (chunks.HasInvalidTagType) {
      containerSymbol.Report(CHUNKS_INVALID_TAG_TYPE_RULE);
    }

    if (chunks.HasInvalidEndTag) {
      containerSymbol.Report(CHUNKS_INVALID_END_TAG_RULE);
    }

    if (chunks.HasInvalidReverseBytes) {
      containerSymbol.Report(CHUNKS_REVERSE_BYTES_REQUIRES_FIXED_STRING_TAG_RULE);
    }

    if (chunks.HasEndTagCollisionWithChunkCase) {
      containerSymbol.Report(CHUNKS_END_TAG_COLLIDES_WITH_CASE_RULE);
    }

    if (chunks.HasMultipleChunkDefaults) {
      containerSymbol.Report(CHUNKS_MULTIPLE_DEFAULTS_RULE);
    }

    if (chunks.HasNonContiguousChunkMembers) {
      containerSymbol.Report(CHUNKS_NON_CONTIGUOUS_MEMBERS_RULE);
    }

    if (chunks.HasDuplicateIChunksInterfaces) {
      containerSymbol.Report(CHUNKS_DUPLICATE_ICHUNKS_INTERFACE_RULE);
    }

    if (chunks.HasIChunksTagMismatch) {
      containerSymbol.Report(CHUNKS_INTERFACE_TAG_MISMATCH_RULE);
    }

    if (chunks.HasInvalidValueType ||
        chunks.HasValueTypeMismatchWithExplicitInterface ||
        chunks.HasInaccessibleValueType) {
      containerSymbol.Report(CHUNKS_INVALID_VALUE_TYPE_RULE);
    }

    var seenTags = new HashSet<string>();
    foreach (var chunk in chunks.Chunks) {
      if (!chunk.IsDefault && chunk.IsTagValid && !seenTags.Add(chunk.TagLiteral)) {
        containerSymbol.Report(CHUNKS_DUPLICATE_TAG_RULE);
        break;
      }
    }

    if (membersWithSymbols != null) {
      var symbolsByName = new Dictionary<string, IBetterSymbol>(membersWithSymbols.Count);
      foreach (var pair in membersWithSymbols) {
        symbolsByName[pair.Member.Name] = pair.BetterSymbol;
      }

      foreach (var entry in chunks.Chunks) {
        if (!symbolsByName.TryGetValue(entry.MemberName, out var memberSymbol)) {
          continue;
        }
        if (entry.HasCombinedCaseAndDefault) {
          memberSymbol.Report(CHUNK_CANNOT_COMBINE_CASE_AND_DEFAULT_RULE);
        }
        if (entry.HasDefaultWithoutSizeType) {
          memberSymbol.Report(CHUNK_DEFAULT_REQUIRES_SIZE_TYPE_RULE);
        }
        if (entry.HasDisallowedByteArrayWithoutSize && !entry.HasDefaultWithoutSizeType) {
          memberSymbol.Report(CHUNK_BYTE_ARRAY_REQUIRES_SIZE_TYPE_RULE);
        }
        if (entry.HasChunkEntryOnChunkCase || entry.HasInvalidChunkEntryTagType) {
          memberSymbol.Report(CHUNK_ENTRY_ONLY_VALID_ON_DEFAULT_RULE);
        }
        if (!entry.IsDefault && !entry.IsTagValid) {
          memberSymbol.Report(CHUNK_CASE_INVALID_TAG_RULE);
        }
        if (entry.HasNonPartialOrSetterInOrderedMode) {
          memberSymbol.Report(CHUNK_MEMBER_MUST_BE_PARTIAL_READONLY_RULE);
        }
        if (entry.HasNonNullableSingletonInOrderedMode) {
          memberSymbol.Report(CHUNK_SINGLETON_MUST_BE_NULLABLE_RULE);
        }
        if (entry.HasNonReadOnlyListInOrderedMode) {
          memberSymbol.Report(CHUNK_REPEATABLE_MUST_BE_IREADONLYLIST_RULE);
        } else if (!entry.IsSupportedMemberType &&
                   !entry.HasChunkEntryOnChunkCase &&
                   !entry.HasInvalidChunkEntryTagType &&
                   !entry.HasDisallowedByteArrayWithoutSize) {
          memberSymbol.Report(CHUNK_CASE_UNSUPPORTED_MEMBER_TYPE_RULE);
        }
        if (entry.HasChunksNameCollision) {
          memberSymbol.Report(CHUNK_NAME_COLLIDES_WITH_CHUNKS_PROPERTY_RULE);
        }
        if (entry.HasIncompatibleValueBase) {
          memberSymbol.Report(CHUNK_VALUE_INCOMPATIBLE_WITH_VALUE_BASE_RULE);
        }
      }
    }
  }

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? typeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    if (!memberSymbol.HasAttribute<ChunkCaseAttribute>() &&
        !memberSymbol.HasAttribute<ChunkDefaultAttribute>()) {
      return;
    }

    var containingType = memberSymbol.GetContainingType();
    if (containingType == null || !containingType.HasAttribute<ChunksAttribute>()) {
      memberSymbol.Report(CHUNK_CASE_REQUIRES_CHUNKS_RULE);
    }
  }
}
