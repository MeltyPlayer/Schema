namespace schema.binary.steps;

public sealed record MemberBinaryStep : IBinaryStep {
  public required ISchemaMember Member { get; init; }
}