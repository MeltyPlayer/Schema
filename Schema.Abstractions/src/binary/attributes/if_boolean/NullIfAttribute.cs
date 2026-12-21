using System;

namespace schema.binary.attributes;

/// <summary>
///   Encodes an always-present nullable scalar, enum, or boolean member using an in-band sentinel value
///   (and optional comparison operator when reading).
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class NullIfAttribute : Attribute {
  public NullIfAttribute(object sentinelValue) {
    this.CompareOp = IfCompare.Equal;
    this.CompareValue = sentinelValue;
    this.Sentinel = sentinelValue;
  }

  public NullIfAttribute(IfCompare compareOp, object compareValue) {
    this.CompareOp = compareOp;
    this.CompareValue = compareValue;
    this.Sentinel = compareOp == IfCompare.Equal ? compareValue : null;
  }

  public IfCompare CompareOp { get; }
  public object? CompareValue { get; }
  public object? Sentinel { get; set; }
}

