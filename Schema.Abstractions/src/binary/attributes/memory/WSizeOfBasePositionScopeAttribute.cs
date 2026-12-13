using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WSizeOfBasePositionScopeAttribute : Attribute {
  public int IncludedHeaderBytes { get; set; } = 0;
  public uint BytesPerUnit { get; set; } = 1;
}

