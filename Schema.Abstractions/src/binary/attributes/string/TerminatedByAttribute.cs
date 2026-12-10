using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class TerminatedByAttribute : Attribute {
  public TerminatedByAttribute(char endToken) {
    this.EndToken = endToken;
  }

  public char EndToken { get; }
}

