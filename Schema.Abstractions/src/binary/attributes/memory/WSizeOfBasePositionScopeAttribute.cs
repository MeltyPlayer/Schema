using System;

namespace schema.binary.attributes;

/// <summary>
///   Writes the total byte size of the enclosing <see cref="BasePositionScopeAttribute"/> block into this integer member.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WSizeOfBasePositionScopeAttribute : Attribute {
  public int IncludedHeaderBytes { get; set; } = 0;
  public uint BytesPerUnit { get; set; } = 1;
}

