namespace schema.binary.steps;

public sealed record PushQueueScopeBinaryStep : IBinaryStep {
  public required string QueueName { get; init; }
}

