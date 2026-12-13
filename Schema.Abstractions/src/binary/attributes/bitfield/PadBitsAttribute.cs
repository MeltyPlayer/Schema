using System;


namespace schema.binary.attributes;

/// <summary>
///   Skips <see cref="Count"/> padding bits immediately before the annotated
///   property within a <see cref="BitFieldSchemaAttribute"/> struct.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class PadBitsAttribute : Attribute {
  public PadBitsAttribute(byte count) {
    this.Count = count;
  }

  public byte Count { get; }
}

