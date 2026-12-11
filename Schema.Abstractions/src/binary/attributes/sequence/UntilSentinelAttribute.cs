using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class UntilSentinelAttribute(object sentinelValue) : Attribute {
  public object SentinelValue { get; } = sentinelValue;

  public bool IncludeTerminator { get; set; }
}

