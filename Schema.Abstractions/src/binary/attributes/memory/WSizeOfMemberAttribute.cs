using System;

namespace schema.binary.attributes;

/// <summary>
///   Attribute for specifying that an integer represents the size of some
///   member.
///
///   <para>
///     Used at write-time to substitute that length in instead of the raw
///     value of this field.
///   </para>
///   <para>
///     If included within an IBinaryDeserializable, this will result in a
///     compile-time error since this is only used at write-time.
///   </para>
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WSizeOfMemberAttribute : Attribute {
  public WSizeOfMemberAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public string OtherMemberName { get; }
  public int IncludedHeaderBytes { get; set; } = 0;
  public uint BytesPerUnit { get; set; } = 1;
}

