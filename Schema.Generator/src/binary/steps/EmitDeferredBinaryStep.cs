namespace schema.binary.steps;

public sealed record EmitDeferredBinaryStep : IBinaryStep {
  public required SchemaKeyModel DeferredKey { get; init; }
  public uint Align { get; init; } = 0;
}

