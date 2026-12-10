using System.Collections.Generic;

using schema.util.generators;

namespace schema.binary.steps;

public sealed record SectionBinaryStep : IGroupBinaryStep {
  public required ISchemaValueMember Member { get; init; }
  public required string SectionName { get; init; }
  public required EquatableArray<IBinaryStep> Children { get; init; }

  IReadOnlyList<IBinaryStep> IGroupBinaryStep.Children => this.Children;
}
