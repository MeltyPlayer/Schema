using System;


namespace schema.binary.attributes;

/// <summary>
///   Maps a <c>partial</c> property on a <see cref="BitFieldSchemaAttribute"/> struct
///   to a contiguous range of bits.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class BitsAttribute : Attribute {
  public BitsAttribute(byte count) {
    this.Count = count;
    this.HasExplicitOffset = false;
  }

  public BitsAttribute(byte offset, byte count) {
    this.Offset = offset;
    this.Count = count;
    this.HasExplicitOffset = true;
  }

  public byte Offset { get; }
  public byte Count { get; }
  public bool HasExplicitOffset { get; }
  public bool SignExtend { get; set; }
}

