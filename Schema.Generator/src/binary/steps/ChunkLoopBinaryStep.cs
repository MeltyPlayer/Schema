namespace schema.binary.steps;

public sealed record ChunkLoopBinaryStep : IBinaryStep {
  public required ChunkLoopModel ChunkLoop { get; init; }
}

