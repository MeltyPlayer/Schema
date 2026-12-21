namespace schema.binary.steps;

public sealed record EmitQueueBinaryStep : IBinaryStep {
  public required SchemaKeyModel QueueKey { get; init; }
}
