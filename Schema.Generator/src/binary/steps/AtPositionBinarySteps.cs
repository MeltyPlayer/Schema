using System.Collections.Generic;

using schema.util.generators;

namespace schema.binary.steps;

public sealed record AtPositionBinarySteps : IBinaryStep {
  public required IOffset Offset { get; init; }
  public required EquatableArray<IBinaryStep> ValidOffsetChildren { get; init; }
  public required EquatableArray<IBinaryStep> InvalidValidOffsetChildren { get; init; }
}