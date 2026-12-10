namespace schema.binary.steps;

public sealed record PadStartBinaryStep : IBinaryStep {
  public required uint Count { get; init; }
}

