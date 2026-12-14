using System.Collections.Generic;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class ChunksValidator : IValueMemberValidator {
  public static readonly Rule CHUNK_CASE_REQUIRES_CHUNKS_RULE
      = new(
          $"{nameof(ChunkCaseAttribute)} requires {nameof(ChunksAttribute)} on container",
          $"Member '{{0}}' uses {nameof(ChunkCaseAttribute)}, but its containing type does not have {nameof(ChunksAttribute)}.");

  public static readonly Rule CHUNKS_INVALID_TAG_TYPE_RULE
      = new(
          $"Invalid {nameof(ChunksAttribute)} tag type",
          $"Container '{{0}}' specifies an unsupported or Undefined tag type on {nameof(ChunksAttribute)}.");

  public static readonly Rule CHUNKS_INVALID_END_TAG_RULE
      = new(
          $"Invalid {nameof(ChunksAttribute)} EndTag",
          $"Container '{{0}}' specifies an EndTag on {nameof(ChunksAttribute)} whose type or range does not match the chunk tag type.");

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
          $"Member '{{0}}' uses {nameof(ChunkCaseAttribute)} with an unsupported member type. Use a singleton type (T or T?) or List<T>.");

  public static void ValidateContainer(
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      ChunksModel? chunks) {
    if (chunks == null) {
      return;
    }

    if (chunks.HasInvalidTagType) {
      containerSymbol.Report(CHUNKS_INVALID_TAG_TYPE_RULE);
    }

    if (chunks.HasInvalidEndTag) {
      containerSymbol.Report(CHUNKS_INVALID_END_TAG_RULE);
    }

    if (chunks.HasNonContiguousChunkMembers) {
      containerSymbol.Report(CHUNKS_NON_CONTIGUOUS_MEMBERS_RULE);
    }

    var seenTags = new HashSet<string>();
    foreach (var chunk in chunks.Chunks) {
      if (chunk.IsTagValid && !seenTags.Add(chunk.TagLiteral)) {
        containerSymbol.Report(CHUNKS_DUPLICATE_TAG_RULE);
        break;
      }
    }
  }

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? typeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    if (!memberSymbol.HasAttribute<ChunkCaseAttribute>()) {
      return;
    }

    var containingType = memberSymbol.GetContainingType();
    if (containingType == null || !containingType.HasAttribute<ChunksAttribute>()) {
      memberSymbol.Report(CHUNK_CASE_REQUIRES_CHUNKS_RULE);
      return;
    }

    var containerChunk =
        ChunksParser.Parse(
            containingType,
            [(valueMember, memberSymbol, typeInfo, boundAttributes)],
            hasNonContiguousChunkMembers: false);
    var entry = containerChunk?.Chunks.Count > 0 ? containerChunk.Chunks[0] : null;
    if (entry != null) {
      if (!entry.IsTagValid) {
        memberSymbol.Report(CHUNK_CASE_INVALID_TAG_RULE);
      }
      if (!entry.IsSupportedMemberType) {
        memberSymbol.Report(CHUNK_CASE_UNSUPPORTED_MEMBER_TYPE_RULE);
      }
    }
  }
}
