namespace schema.binary.steps;

public sealed record FixedSizeBinaryStep : IBinaryStep {
  public uint? ConstSizeBytes { get; init; }
  public IChain<IAccessChainNode>? DynamicSizeChain { get; init; }
  public string? DynamicSizeRawName { get; init; }
  public bool DynamicSizeIsUInt64 { get; init; }
  public byte FillByte { get; init; } = 0;
  public uint AlignEnd { get; init; } = 0;
  public string? MemberName { get; init; } = null;

  public bool IsDynamic
    => this.DynamicSizeChain != null || this.DynamicSizeRawName != null;
}

