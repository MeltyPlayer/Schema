namespace schema.binary.steps;

public sealed record PadEndBinaryStep : IBinaryStep {
  public required uint Count { get; init; }
}

