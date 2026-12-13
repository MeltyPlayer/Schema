using System;

namespace schema.binary.attributes;

/// <summary>
///   Marks a <see cref="BinarySchemaAttribute"/> container whose trailing
///   <see cref="ChunkAttribute"/> members are read in a tag-size chunk loop and
///   written in declaration order.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    AllowMultiple = false)]
public class ChunkLoopAttribute : Attribute {
  public ChunkLoopAttribute()
      : this(typeof(string), IntegerType.UInt32) {
    this.TagCharCount = 4;
  }

  public ChunkLoopAttribute(
      uint tagCharCount,
      IntegerType sizeType = IntegerType.UInt32)
      : this(typeof(string), sizeType) {
    this.TagCharCount = tagCharCount;
  }

  public ChunkLoopAttribute(
      IntegerType tagType,
      IntegerType sizeType = IntegerType.UInt32) {
    this.TagIntegerType = tagType;
    this.SizeType = sizeType;
  }

  public ChunkLoopAttribute(
      Type tagType,
      IntegerType sizeType = IntegerType.UInt32) {
    this.TagType = tagType;
    this.TagIntegerType = WireTypeConverter.ToIntegerTypeOrUndefined(tagType);
    this.SizeType = sizeType;
    if (tagType == typeof(string)) {
      this.TagCharCount = 4;
    }
  }

  public Type? TagType { get; }
  public IntegerType TagIntegerType { get; }
  public IntegerType SizeType { get; set; }
  /// <summary>
  ///   Header bytes already included in <see cref="SizeType"/> (subtracted when scoping payload read).
  /// </summary>
  public int IncludedHeaderBytes { get; set; } = 0;
  public object? EndTag { get; set; }
  public bool EndTagIncludesSize { get; set; } = false;
  public uint TagCharCount { get; set; } = 0;
  public uint PaddingAlign { get; set; } = 1;
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="ChunkLoopAttribute"/>
/// <typeparam name="TTag">Tag type stored in each chunk header.</typeparam>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    AllowMultiple = false)]
public sealed class ChunkLoopAttribute<TTag>(
    IntegerType sizeType = IntegerType.UInt32)
    : ChunkLoopAttribute(typeof(TTag), sizeType);
#endif

