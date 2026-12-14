using System;

namespace schema.binary.attributes;

/// <summary>
///   Maps a chunk tag inside a <see cref="ChunksAttribute"/> container to a
///   singleton (<c>T?</c>) or repeatable (<c>IReadOnlyList&lt;T&gt;</c> / <c>List&lt;T&gt;</c>) member.
/// </summary>
[AttributeUsage(
    AttributeTargets.Field | AttributeTargets.Property,
    AllowMultiple = false)]
public sealed class ChunkCaseAttribute(object tag) : Attribute {
  public object Tag { get; } = tag;
}

