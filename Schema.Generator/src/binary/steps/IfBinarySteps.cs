using schema.binary.attributes;
using schema.util.generators;

namespace schema.binary.steps;

public sealed record IfBinarySteps : IBinaryStep {
  public IIfAttribute? Attribute { get; init; }
  public bool IsNotEof { get; init; }
  public uint? MinRemainingBytes { get; init; }
  public required ISchemaValueMember Member { get; init; }

  public required EquatableArray<IBinaryStep> TrueChildren { get; init; }
  public required EquatableArray<IBinaryStep> FalseChildren { get; init; }
}

