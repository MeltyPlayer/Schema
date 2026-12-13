using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads sequence elements until a predicate method returns <see langword="true"/>, optionally including or writing a terminator.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class UntilPredicateAttribute(string predicateName) : Attribute {
  public string PredicateName { get; } = predicateName;

  public bool IncludeTerminator { get; set; }
  public string? Terminator { get; set; }
}

