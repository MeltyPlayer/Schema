using schema.binary.attributes;
using schema.util.generators;

namespace schema.binary.steps;

public sealed record IfBooleanBinarySteps : IBinaryStep {
  public required IIfBooleanAttribute Attribute { get; init; }
  public required ISchemaValueMember Member { get; init; }

  public required EquatableArray<IBinaryStep> TrueChildren { get; init; }
  public required EquatableArray<IBinaryStep> FalseChildren { get; init; }
}