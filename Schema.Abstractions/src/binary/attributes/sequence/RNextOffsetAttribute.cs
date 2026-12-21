using System;

namespace schema.binary.attributes;

/// <summary>
/// Reads a linked-list sequence by following an integer next-offset member on each element.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RNextOffsetAttribute : Attribute {
  public RNextOffsetAttribute(string nextOffsetMemberName) {
    this.NextOffsetMemberName = nextOffsetMemberName;
  }

  public string NextOffsetMemberName { get; }

  /// <summary>Sentinel value terminating the linked list (defaults to 0).</summary>
  public long NullValue { get; set; } = 0;

  /// <summary>Optional earlier integer member on the containing type added to each non-null offset.</summary>
  public string? Base { get; set; }

  /// <summary>When true, each non-null next offset is relative to the start position of the current node.</summary>
  public bool SelfRelative { get; set; }

  /// <summary>When true, offsets are measured backward from the end of the stream.</summary>
  public bool FromEnd { get; set; }

  /// <summary>Multiplier applied to each non-null offset before shifting/seeking (defaults to 1).</summary>
  public uint BytesPerUnit { get; set; } = 1;

  /// <summary>Constant signed byte bias added after scaling and origin subtraction.</summary>
  public long OffsetBias { get; set; }

  /// <summary>Virtual origin subtracted from scaled offset before applying bias and base.</summary>
  public long PointerOrigin { get; set; }

  /// <summary>Optional bitmask applied to raw unsigned bits before scaling (0 means no mask).</summary>
  public ulong AddressMask { get; set; }
}

