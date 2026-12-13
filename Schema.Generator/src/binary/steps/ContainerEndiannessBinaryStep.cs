using System.Collections.Generic;

using schema.util.generators;

namespace schema.binary.steps;

public sealed record ContainerEndiannessBinaryStep : IGroupBinaryStep {
  public required EndiannessModel Endianness { get; init; }
  public required EquatableArray<IBinaryStep> Children { get; init; }
  IReadOnlyList<IBinaryStep> IGroupBinaryStep.Children => this.Children;
}