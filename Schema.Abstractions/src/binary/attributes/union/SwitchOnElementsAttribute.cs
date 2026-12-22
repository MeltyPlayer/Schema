using System;

namespace schema.binary.attributes;

/// <summary>
///   Marks a sequence member whose elements are read polymorphically by reading an
///   inline tag before each element and dispatching via <see cref="SwitchCaseAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class SwitchOnElementsAttribute : Attribute {
  public SwitchOnElementsAttribute(IntegerType tagType) {
    this.TagIntegerType = tagType;
  }

  public SwitchOnElementsAttribute(Type tagType) {
    this.TagType = tagType;
    this.TagIntegerType = WireTypeConverter.ToIntegerTypeOrUndefined(tagType);
  }

  public Type? TagType { get; }
  public IntegerType TagIntegerType { get; }

  /// <summary>
  ///   Optional inline chunk payload size type immediately following the tag.
  /// </summary>
  public IntegerType SizeType { get; set; } = IntegerType.Undefined;

  /// <summary>
  ///   Header bytes already included in <see cref="SizeType"/> (subtracted when scoping payload read).
  /// </summary>
  public int IncludedHeaderBytes { get; set; } = 0;

  /// <summary>
  ///   Optional sentinel tag that ends the sequence immediately when read.
  /// </summary>
  public object? EndTag { get; set; }

  /// <summary>
  ///   Whether reading/writing <see cref="EndTag"/> also includes an empty <see cref="SizeType"/> field.
  /// </summary>
  public bool EndTagIncludesSize { get; set; } = false;

  /// <summary>
  ///   Fixed ASCII/encoded character count when <see cref="TagType"/> is <see cref="string"/>.
  /// </summary>
  public uint TagCharCount { get; set; } = 0;

  /// <summary>
  ///   When <see langword="true"/>, reads the tag only to select the case and rewinds the reader
  ///   back to the start of the tag before reading the case type, and skips writing a separate
  ///   tag prefix before writing the case type.
  /// </summary>
  public bool PeekTag { get; set; } = false;

  /// <summary>
  ///   When <see langword="true"/> alongside <see cref="EndTag"/>, hitting <see cref="EndTag"/>
  ///   rewinds the reader back to before the end tag instead of consuming it (so subsequent
  ///   members can read it), and omits writing <see cref="EndTag"/> at the end of the sequence.
  /// </summary>
  public bool PeekEndTag { get; set; } = false;

  /// <summary>
  ///   When <see langword="true"/> with a fixed-length string tag (<see cref="TagCharCount"/> &gt; 0),
  ///   reverses the wire bytes of each read/written tag (for endian-swapped 4CC chunk tags).
  /// </summary>
  public bool ReverseBytes { get; set; } = false;
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="SwitchOnElementsAttribute"/>
/// <typeparam name="TTag">Tag type read before each union element.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SwitchOnElementsAttribute<TTag>()
    : SwitchOnElementsAttribute(typeof(TTag));
#endif

