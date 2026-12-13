using System.Collections.Generic;

using schema.util.generators;

namespace schema.binary.steps;

public sealed record TransformBinaryStep : IGroupBinaryStep {
  public required TransformModel Transform { get; init; }
  public required EquatableArray<IBinaryStep> Children { get; init; }

  IReadOnlyList<IBinaryStep> IGroupBinaryStep.Children => this.Children;
}
