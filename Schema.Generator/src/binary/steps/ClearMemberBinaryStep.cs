namespace schema.binary.steps;

public sealed record ClearMemberBinaryStep : IBinaryStep {
  public required ISchemaValueMember Member { get; init; }
}