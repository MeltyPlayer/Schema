using System;

namespace schema.binary.attributes;

/// <summary>
///   Validates that a numeric member's value lies within [<see cref="Min"/>, <see cref="Max"/>]
///   after reading and before writing.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ValidateRangeAttribute : Attribute {
  public ValidateRangeAttribute(long min, long max) {
    this.Min = min;
    this.Max = max;
  }

  public ValidateRangeAttribute(ulong min, ulong max) {
    this.Min = min;
    this.Max = max;
  }

  public ValidateRangeAttribute(double min, double max) {
    this.Min = min;
    this.Max = max;
  }

  public ValidateRangeAttribute(object min, object max) {
    this.Min = min;
    this.Max = max;
  }

  public object Min { get; }
  public object Max { get; }
}

/// <summary>
///   Runs a validation predicate on read and write, throwing if it returns <c>false</c>.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property,
    AllowMultiple = true)]
public sealed class AssertAttribute(string predicateMethodName) : Attribute {
  public string PredicateMethodName { get; } = predicateMethodName;
}

