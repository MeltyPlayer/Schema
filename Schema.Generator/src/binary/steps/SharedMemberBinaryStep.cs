using System.Collections.Generic;

using schema.util.generators;

namespace schema.binary.steps;

public sealed record SharedMemberBinaryStep : IGroupBinaryStep {
  public required ISchemaValueMember Member { get; init; }
  public required EquatableArray<IBinaryStep> Children { get; init; }

  IReadOnlyList<IBinaryStep> IGroupBinaryStep.Children => this.Children;
}

public sealed record SharedMemberBeginEndBinaryStep : IGroupBinaryStep {
  public required ISchemaValueMember Member { get; init; }
  public required EquatableArray<IBinaryStep> Children { get; init; }

  IReadOnlyList<IBinaryStep> IGroupBinaryStep.Children => this.Children;
}
