namespace schema.binary.steps;

public sealed record EmitSectionBinaryStep : IBinaryStep {
  public required string SectionName { get; init; }
}
