using System.Collections.Generic;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class ChunkLoopValidator : IValueMemberValidator {
  public static readonly Rule CHUNK_REQUIRES_CHUNK_LOOP_RULE
      = new(
          $"{nameof(ChunkAttribute)} requires {nameof(ChunkLoopAttribute)} on container",
          $"Member '{{0}}' uses {nameof(ChunkAttribute)}, but its containing type does not have {nameof(ChunkLoopAttribute)}.");

  public static readonly Rule CHUNK_LOOP_INVALID_TAG_TYPE_RULE
      = new(
          $"Invalid {nameof(ChunkLoopAttribute)} tag type",
          $"Container '{{0}}' specifies an unsupported or Undefined tag type on {nameof(ChunkLoopAttribute)}.");

  public static readonly Rule CHUNK_LOOP_INVALID_END_TAG_RULE
      = new(
          $"Invalid {nameof(ChunkLoopAttribute)} EndTag",
          $"Container '{{0}}' specifies an EndTag on {nameof(ChunkLoopAttribute)} whose type or range does not match the chunk tag type.");

  public static readonly Rule CHUNK_LOOP_NON_CONTIGUOUS_MEMBERS_RULE
      = new(
          $"{nameof(ChunkAttribute)} members must be trailing",
          $"Container '{{0}}' has non-chunk members serialized after [{nameof(ChunkAttribute)}] members.");

  public static readonly Rule CHUNK_LOOP_DUPLICATE_TAG_RULE
      = new(
          $"Duplicate {nameof(ChunkAttribute)} tag in container",
          $"Container '{{0}}' defines multiple members with the same {nameof(ChunkAttribute)} tag.");

  public static readonly Rule CHUNK_INVALID_TAG_RULE
      = new(
          $"Invalid {nameof(ChunkAttribute)} tag value",
          $"Member '{{0}}' has a {nameof(ChunkAttribute)} tag whose type or range does not match the container's {nameof(ChunkLoopAttribute)} tag type.");

  public static readonly Rule CHUNK_UNSUPPORTED_MEMBER_TYPE_RULE
      = new(
          $"Unsupported {nameof(ChunkAttribute)} member type",
          $"Member '{{0}}' uses {nameof(ChunkAttribute)} with an unsupported member type. Use a singleton type (T or T?) or List<T>.");

  public static void ValidateContainer(
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      ChunkLoopModel? chunkLoop) {
    if (chunkLoop == null) {
      return;
    }

    if (chunkLoop.HasInvalidTagType) {
      containerSymbol.Report(CHUNK_LOOP_INVALID_TAG_TYPE_RULE);
    }

    if (chunkLoop.HasInvalidEndTag) {
      containerSymbol.Report(CHUNK_LOOP_INVALID_END_TAG_RULE);
    }

    if (chunkLoop.HasNonContiguousChunkMembers) {
      containerSymbol.Report(CHUNK_LOOP_NON_CONTIGUOUS_MEMBERS_RULE);
    }

    var seenTags = new HashSet<string>();
    foreach (var chunk in chunkLoop.Chunks) {
      if (chunk.IsTagValid && !seenTags.Add(chunk.TagLiteral)) {
        containerSymbol.Report(CHUNK_LOOP_DUPLICATE_TAG_RULE);
        break;
      }
    }
  }

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? typeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    if (!memberSymbol.HasAttribute<ChunkAttribute>()) {
      return;
    }

    var containingType = memberSymbol.GetContainingType();
    if (containingType == null || !containingType.HasAttribute<ChunkLoopAttribute>()) {
      memberSymbol.Report(CHUNK_REQUIRES_CHUNK_LOOP_RULE);
      return;
    }

    var containerChunk =
        ChunkLoopParser.Parse(
            containingType,
            [(valueMember, memberSymbol, typeInfo, boundAttributes)],
            hasNonContiguousChunkMembers: false);
    var entry = containerChunk?.Chunks.Count > 0 ? containerChunk.Chunks[0] : null;
    if (entry != null) {
      if (!entry.IsTagValid) {
        memberSymbol.Report(CHUNK_INVALID_TAG_RULE);
      }
      if (!entry.IsSupportedMemberType) {
        memberSymbol.Report(CHUNK_UNSUPPORTED_MEMBER_TYPE_RULE);
      }
    }
  }
}
