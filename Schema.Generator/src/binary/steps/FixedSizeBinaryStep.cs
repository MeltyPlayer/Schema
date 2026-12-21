namespace schema.binary.steps;

public sealed record FixedSizeBinaryStep : IBinaryStep {
  public required uint SizeBytes { get; init; }
  public byte FillByte { get; init; } = 0;
}

