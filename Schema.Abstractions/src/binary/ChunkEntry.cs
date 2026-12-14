namespace schema.binary;

/// <summary>
///   Represents an ordered tag-payload entry inside an <see cref="IChunks"/> container.
/// </summary>
public readonly record struct ChunkEntry<TTag, TValue>(
    TTag Tag,
    TValue Value);

