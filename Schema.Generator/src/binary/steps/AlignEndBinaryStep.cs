namespace schema.binary.steps;

public sealed record AlignEndBinaryStep : IBinaryStep {
  public required AlignEndModel Attribute { get; init; }
}