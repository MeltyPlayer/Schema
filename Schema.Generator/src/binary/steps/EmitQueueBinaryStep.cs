namespace schema.binary.steps;

public sealed record EmitQueueBinaryStep : IBinaryStep {
  public required string QueueName { get; init; }
}
