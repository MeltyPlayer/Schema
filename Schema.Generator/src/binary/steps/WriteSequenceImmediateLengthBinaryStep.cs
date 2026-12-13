namespace schema.binary.steps;

public sealed record WriteSequenceImmediateLengthBinaryStep : IBinaryStep {
  public required ISchemaValueMember Member { get; init; }
  public required ISequenceMemberType SequenceMemberType { get; init; }
}

