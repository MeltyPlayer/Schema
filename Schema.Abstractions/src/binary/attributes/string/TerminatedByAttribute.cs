using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads and writes a string terminated by the specified character.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class TerminatedByAttribute : Attribute {
  public TerminatedByAttribute(char endToken) {
    this.EndToken = endToken;
  }

  public char EndToken { get; }
}

