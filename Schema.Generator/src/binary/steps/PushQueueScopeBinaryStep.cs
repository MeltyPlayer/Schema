namespace schema.binary.steps;

public sealed record PushQueueScopeBinaryStep : IBinaryStep {
  public required SchemaKeyModel QueueKey { get; init; }
}

