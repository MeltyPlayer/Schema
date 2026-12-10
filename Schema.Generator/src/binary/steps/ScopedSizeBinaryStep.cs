using System.Collections.Generic;

using schema.binary.attributes;
using schema.util.generators;

namespace schema.binary.steps;

public sealed record ScopedSizeBinaryStep : IGroupBinaryStep {
  public required string MemberName { get; init; }
  public required IScopedSizeAttribute Attribute { get; init; }
  public required EquatableArray<IBinaryStep> Children { get; init; }
  IReadOnlyList<IBinaryStep> IGroupBinaryStep.Children => this.Children;
}

