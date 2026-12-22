using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads and writes a sequence terminated by a sentinel element value.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class UntilSentinelAttribute(object sentinelValue) : Attribute {
  public object SentinelValue { get; } = sentinelValue;

  public bool IncludeTerminator { get; set; }

  /// <summary>
  ///   When <see langword="true"/> on a sequence of <see cref="BinarySchemaAttribute"/>
  ///   elements, reads and checks only the element's first serialized member for
  ///   <see cref="SentinelValue"/> instead of deserializing an entire terminator element,
  ///   and writes only that first member's sentinel on serialization.
  /// </summary>
  public bool FirstMemberOnly { get; set; }
}

