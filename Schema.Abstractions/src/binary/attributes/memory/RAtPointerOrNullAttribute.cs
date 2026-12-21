using System;


namespace schema.binary.attributes;

/// <summary>
///   Seeks to the stream offset specified by a pointer member to read the annotated nullable member, or sets it to <c>null</c> when the pointer equals <paramref name="nullValue"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RAtPointerOrNullAttribute(string offsetName, long nullValue = 0)
    : Attribute, IAtPointerAttribute {
  public string? OffsetName { get; } = offsetName;
  public long? ConstOffset => null;
  public long? NullValue { get; } = nullValue;
  public string? Base { get; set; }
  public bool SelfRelative { get; set; }
  public bool FromEnd { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  public bool NullIfZeroResolved { get; set; }
  public ulong AddressMask { get; set; }
  public string? Resolver { get; set; }
  public string? Index { get; set; }
  public uint Stride { get; set; }
}