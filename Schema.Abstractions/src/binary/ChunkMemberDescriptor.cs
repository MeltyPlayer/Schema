using System;

namespace schema.binary;

/// <summary>
///   Describes a declared <see cref="attributes.ChunkCaseAttribute"/> or
///   <see cref="attributes.ChunkDefaultAttribute"/> slot on an <see cref="IChunks"/> container.
/// </summary>
public sealed record ChunkMemberDescriptor(
    string MemberName,
    object? Tag,
    Type PayloadType,
    bool IsRepeatable,
    bool IsDefault);

