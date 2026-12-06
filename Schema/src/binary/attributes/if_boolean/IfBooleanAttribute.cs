using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class IfBooleanAttribute : Attribute {
  public IfBooleanAttribute(SchemaIntegerType lengthType) {
    this.ImmediateBooleanType = lengthType;
  }

  public IfBooleanSourceType SourceType => IfBooleanSourceType.IMMEDIATE_VALUE;
  public SchemaIntegerType ImmediateBooleanType { get; }
}