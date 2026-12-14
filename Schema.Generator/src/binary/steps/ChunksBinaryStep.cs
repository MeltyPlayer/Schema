namespace schema.binary.steps;

public sealed record ChunksBinaryStep : IBinaryStep {
  public required ChunksModel Chunks { get; init; }
}

