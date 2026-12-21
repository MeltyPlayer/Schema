namespace schema.binary.steps;

public sealed record MarkLabelBinaryStep : IBinaryStep {
  public required SchemaKeyModel LabelKey { get; init; }
}

