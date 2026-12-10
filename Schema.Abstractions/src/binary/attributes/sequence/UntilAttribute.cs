using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class UntilAttribute : Attribute {
  public UntilAttribute(string predicateName) {
    this.PredicateName = predicateName;
    this.HasPredicate = true;
  }

  public UntilAttribute(object sentinelValue) {
    this.SentinelValue = sentinelValue;
    this.HasPredicate = false;
  }

  public string? PredicateName { get; }
  public object? SentinelValue { get; }
  public bool HasPredicate { get; }

  public bool IncludeTerminator { get; set; }
  public string? Terminator { get; set; }
}

