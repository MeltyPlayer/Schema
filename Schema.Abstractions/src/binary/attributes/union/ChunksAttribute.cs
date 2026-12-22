using System;

namespace schema.binary.attributes;

/// <summary>
///   Marks a <see cref="BinarySchemaAttribute"/> container whose trailing
///   <see cref="ChunkCaseAttribute"/> (and optional <see cref="ChunkDefaultAttribute"/>)
///   members are read in a tag-size chunk loop and written in order.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    AllowMultiple = false)]
public class ChunksAttribute : Attribute {
  public ChunksAttribute()
      : this(typeof(string), IntegerType.UInt32) {
    this.TagCharCount = 4;
  }

  public ChunksAttribute(
      uint tagCharCount,
      IntegerType sizeType = IntegerType.UInt32)
      : this(typeof(string), sizeType) {
    this.TagCharCount = tagCharCount;
  }

  public ChunksAttribute(
      IntegerType tagType,
      IntegerType sizeType = IntegerType.UInt32) {
    this.TagIntegerType = tagType;
    this.SizeType = sizeType;
  }

  public ChunksAttribute(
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
  public uint Align { get; set; } = 1;

  /// <summary>
  ///   When <see langword="true"/> with a fixed-length string tag (<see cref="TagCharCount"/> &gt; 0),
  ///   reverses the wire bytes of each read/written tag (for endian-swapped 4CC chunk tags).
  /// </summary>
  public bool ReverseBytes { get; set; } = false;

  /// <summary>
  ///   Optional common base/interface type exposed via <see cref="IChunks{TTag, TValueBase}"/>.
  ///   When omitted, the generator infers the most specific shared base type or interface.
  /// </summary>
  public Type? ValueType { get; set; }

  /// <summary>
  ///   Forces ordered <see cref="IChunks"/> generation on deserialize-only containers even when
  ///   <see cref="IChunks"/> / <see cref="IChunks{TTag, TValueBase}"/> is not explicitly implemented.
  /// </summary>
  public bool PreserveOrder { get; set; } = false;
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="ChunksAttribute"/>
/// <typeparam name="TTag">Tag type stored in each chunk header.</typeparam>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    AllowMultiple = false)]
public sealed class ChunksAttribute<TTag>(
    IntegerType sizeType = IntegerType.UInt32)
    : ChunksAttribute(typeof(TTag), sizeType);

/// <inheritdoc cref="ChunksAttribute"/>
/// <typeparam name="TTag">Tag type stored in each chunk header.</typeparam>
/// <typeparam name="TValueBase">Common base/interface type exposed via <see cref="IChunks{TTag, TValueBase}"/>.</typeparam>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct,
    AllowMultiple = false)]
public sealed class ChunksAttribute<TTag, TValueBase>
    : ChunksAttribute {
  public ChunksAttribute(IntegerType sizeType = IntegerType.UInt32)
      : base(typeof(TTag), sizeType) {
    this.ValueType = typeof(TValueBase);
  }
}
#endif

