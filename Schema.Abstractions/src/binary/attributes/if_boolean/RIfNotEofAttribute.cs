using System;

namespace schema.binary.attributes;

/// <summary>
///   Reads a trailing nullable member only when the reader is not at EOF.
///   When writing, emits the member if non-null.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RIfNotEofAttribute : Attribute;

