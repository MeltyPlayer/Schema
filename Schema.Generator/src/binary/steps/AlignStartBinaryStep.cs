using schema.binary.attributes;

namespace schema.binary.steps;

public sealed record AlignStartBinaryStep : IBinaryStep {
  public required BoundAlignStart Attribute { get; init; }
}