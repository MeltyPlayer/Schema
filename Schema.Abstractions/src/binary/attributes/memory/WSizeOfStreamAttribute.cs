using System;

namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WSizeOfStreamAttribute : Attribute {
  public int IncludedHeaderBytes { get; set; } = 0;
  public uint BytesPerUnit { get; set; } = 1;
}

