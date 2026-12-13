using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads and writes a sequence terminated by a sentinel element value.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class UntilSentinelAttribute(object sentinelValue) : Attribute {
  public object SentinelValue { get; } = sentinelValue;

  public bool IncludeTerminator { get; set; }
}

