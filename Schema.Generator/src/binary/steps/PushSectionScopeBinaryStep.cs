namespace schema.binary.steps;

public sealed record PushSectionScopeBinaryStep : IBinaryStep {
  public required string SectionName { get; init; }
}

