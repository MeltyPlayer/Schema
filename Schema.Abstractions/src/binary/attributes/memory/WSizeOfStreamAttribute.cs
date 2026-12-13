using System;

namespace schema.binary.attributes;

/// <summary>
///   Writes the total byte size of the written output stream into this integer member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WSizeOfStreamAttribute : Attribute {
  public int IncludedHeaderBytes { get; set; } = 0;
  public uint BytesPerUnit { get; set; } = 1;
}

