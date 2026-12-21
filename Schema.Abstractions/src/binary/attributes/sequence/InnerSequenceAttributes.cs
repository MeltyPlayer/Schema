using System;

namespace schema.binary.attributes;

/// <summary>
/// Prefixes each inner sequence in a nested collection with an element count when reading and writing.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class InnerElementCountAttribute : Attribute {
  public InnerElementCountAttribute(IntegerType lengthType) {
    this.Method = SequenceCountType.ImmediateValue;
    this.LengthType = lengthType;
  }

  public InnerElementCountAttribute(Type lengthType) {
    this.Method = SequenceCountType.ImmediateValue;
    this.LengthType = WireTypeConverter.ToIntegerTypeOrUndefined(lengthType);
  }

  public InnerElementCountAttribute(uint constLength) {
    this.Method = SequenceCountType.ConstLength;
    this.ConstLength = constLength;
  }

  public InnerElementCountAttribute(string otherMemberName) {
    this.Method = SequenceCountType.OtherMember;
    this.OtherMemberName = otherMemberName;
  }

  public SequenceCountType Method { get; }
  public IntegerType LengthType { get; }
  public uint ConstLength { get; }
  public string? OtherMemberName { get; }
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="InnerElementCountAttribute"/>
/// <typeparam name="T">Integer type used to store each inner sequence's element count.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerElementCountAttribute<T>()
    : InnerElementCountAttribute(typeof(T));
#endif

/// <summary>
/// Reads each inner sequence using an element count from another integer or sequence member on read.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerRElementCountAttribute(string otherMemberName) : Attribute {
  public string OtherMemberName { get; } = otherMemberName;
}

/// <summary>
/// Reads each inner sequence using a byte count from another integer or sequence member on read.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerRSequenceByteCountAttribute(string otherMemberName) : Attribute {
  public string OtherMemberName { get; } = otherMemberName;
}

/// <summary>
/// Reads and writes each inner sequence terminated by a sentinel element value.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerUntilSentinelAttribute(object sentinelValue) : Attribute {
  public object SentinelValue { get; } = sentinelValue;
  public bool IncludeTerminator { get; set; } = false;
}

/// <summary>
/// Reads each inner sequence until reaching the end of the stream or scoped container.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerRUntilEofAttribute : Attribute;

/// <summary>
/// Prefixes each string in a sequence with its character count when reading and writing.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class InnerCharCountAttribute : Attribute {
  public InnerCharCountAttribute(IntegerType lengthType) {
    this.Method = StringCountType.ImmediateValue;
    this.LengthType = lengthType;
  }

  public InnerCharCountAttribute(Type lengthType) {
    this.Method = StringCountType.ImmediateValue;
    this.LengthType = WireTypeConverter.ToIntegerTypeOrUndefined(lengthType);
  }

  public InnerCharCountAttribute(uint constLength) {
    this.Method = StringCountType.Const;
    this.ConstLength = constLength;
  }

  public StringCountType Method { get; }
  public IntegerType LengthType { get; }
  public uint ConstLength { get; }
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="InnerCharCountAttribute"/>
/// <typeparam name="T">Integer type used to store each string's character count.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerCharCountAttribute<T>()
    : InnerCharCountAttribute(typeof(T));
#endif

/// <summary>
/// Reads and writes each string in a sequence as a null-terminated string.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerNullTerminatedAttribute : Attribute;

/// <summary>
/// Reads and writes each string in a sequence terminated by the specified character.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerTerminatedByAttribute(char terminator) : Attribute {
  public char Terminator { get; } = terminator;
}

