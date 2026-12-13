using System.Collections.Generic;

using schema.util.generators;

namespace schema.binary.steps;

public sealed record NullableGuardBinaryStep : IGroupBinaryStep {
  public required string MemberName { get; init; }
  public required bool EmitEmptyTrackInElse { get; init; }
  public required EquatableArray<IBinaryStep> Children { get; init; }

  IReadOnlyList<IBinaryStep> IGroupBinaryStep.Children => this.Children;
}

