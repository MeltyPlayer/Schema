using System;


namespace schema.binary.attributes;

/// <summary>
/// Reads sequence elements until reaching the end of the stream or scoped container.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RUntilEofAttribute : Attribute {
  public RUntilEofAttribute() { }
}

