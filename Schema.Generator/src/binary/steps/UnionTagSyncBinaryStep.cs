namespace schema.binary.steps;

public sealed record UnionTagSyncBinaryStep : IBinaryStep {
  public required ISchemaValueMember Member { get; init; }
  public required IUnionMemberType UnionMemberType { get; init; }
}

