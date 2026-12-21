namespace schema.binary.steps;

public sealed record CaptureMemberStartBinaryStep : IBinaryStep {
  public required string MemberName { get; init; }
}

