using System;

namespace schema.binary.attributes;

/// <summary>
///   Marks a position label within the enclosing <see cref="BasePositionScopeAttribute"/>
///   at the start of the annotated member (after <see cref="AlignStartAttribute"/> and
///   inside conditionals), without flushing deferred data.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property | AttributeTargets.Method,
                AllowMultiple = true)]
public sealed class WMarkLabelAttribute : Attribute {
  public WMarkLabelAttribute(string name) {
    this.Name = name;
    this.Key = name;
  }

  public WMarkLabelAttribute(object key) {
    this.Name = key as string ?? string.Empty;
    this.Key = key;
  }

  public string Name { get; }
  public object Key { get; }
}

