using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class UntilPredicateAttribute(string predicateName) : Attribute {
  public string PredicateName { get; } = predicateName;

  public bool IncludeTerminator { get; set; }
  public string? Terminator { get; set; }
}

