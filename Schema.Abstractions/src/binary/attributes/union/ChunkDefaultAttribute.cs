using System;

namespace schema.binary.attributes;

/// <summary>
///   Captures chunks whose tag does not match any declared <see cref="ChunkCaseAttribute"/>
///   inside a sized <see cref="ChunksAttribute"/> container.
/// </summary>
[AttributeUsage(
    AttributeTargets.Field | AttributeTargets.Property,
    AllowMultiple = false)]
public sealed class ChunkDefaultAttribute : Attribute;

