namespace schema.binary.steps;

public sealed record EmitSectionBinaryStep : IBinaryStep {
  public required SectionModel Section { get; init; }
}

