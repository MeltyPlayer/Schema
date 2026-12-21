using System.Collections.Generic;

using schema.util.generators;

namespace schema.binary.steps;

public sealed record DeferredBinaryStep : IGroupBinaryStep {
  public required ISchemaValueMember Member { get; init; }
  public required SchemaKeyModel DeferredKey { get; init; }
  public required EquatableArray<IBinaryStep> Children { get; init; }

  IReadOnlyList<IBinaryStep> IGroupBinaryStep.Children => this.Children;
}

