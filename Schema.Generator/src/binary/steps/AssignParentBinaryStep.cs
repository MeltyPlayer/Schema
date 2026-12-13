namespace schema.binary.steps;

public sealed record AssignParentBinaryStep : IBinaryStep {
  public required string MemberName { get; init; }
}

