namespace schema.binary.steps;

public sealed record SkipToPositionBinaryStep : IBinaryStep {
  public long? ConstBytePosition { get; init; }
  public IChain<IAccessChainNode>? DynamicBytePositionChain { get; init; }
  public string? DynamicBytePositionRawName { get; init; }
  public bool DynamicBytePositionIsUInt64 { get; init; }
  public byte FillByte { get; init; } = 0;
  public string? MemberName { get; init; } = null;

  public bool IsDynamic
    => this.DynamicBytePositionChain != null ||
       this.DynamicBytePositionRawName != null;
}
