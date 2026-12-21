namespace schema.binary.steps;

public sealed record CapturePositionBinaryStep : IBinaryStep {
  public required string MemberName { get; init; }
  public bool IsSequence { get; init; }
}

