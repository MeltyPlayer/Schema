namespace schema.binary.steps;

public sealed record SkipBytesBinaryStep : IBinaryStep {
  public required uint Count { get; init; }
}

