namespace schema.binary.steps;

public sealed record SkipToPositionBinaryStep : IBinaryStep {
  public required long BytePosition { get; init; }
  public byte FillByte { get; init; } = 0;
  public string? MemberName { get; init; } = null;
}
