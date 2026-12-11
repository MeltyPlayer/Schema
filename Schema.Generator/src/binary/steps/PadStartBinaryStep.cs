namespace schema.binary.steps;

public sealed record PadStartBinaryStep : IBinaryStep {
  public required uint Count { get; init; }
  public byte FillByte { get; init; } = 0;
}

