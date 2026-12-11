using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class IfAttribute : Attribute {
  public IfAttribute(SchemaIntegerType lengthType) {
    this.ImmediateBooleanType = lengthType;
  }

  public IfSourceType SourceType => IfSourceType.ImmediateValue;
  public SchemaIntegerType ImmediateBooleanType { get; }
}

