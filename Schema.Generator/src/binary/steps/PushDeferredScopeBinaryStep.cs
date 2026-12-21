namespace schema.binary.steps;

public sealed record PushDeferredScopeBinaryStep : IBinaryStep {
  public required SchemaKeyModel DeferredKey { get; init; }
}

