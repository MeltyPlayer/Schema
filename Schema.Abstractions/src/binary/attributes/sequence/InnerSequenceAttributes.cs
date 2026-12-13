using System;

namespace schema.binary.attributes;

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
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerElementCountAttribute<T>()
    : InnerElementCountAttribute(typeof(T));
#endif

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerRElementCountAttribute(string otherMemberName) : Attribute {
  public string OtherMemberName { get; } = otherMemberName;
}

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerUntilSentinelAttribute(object sentinelValue) : Attribute {
  public object SentinelValue { get; } = sentinelValue;
  public bool IncludeTerminator { get; set; } = false;
}

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerRUntilEofAttribute : Attribute;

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
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerCharCountAttribute<T>()
    : InnerCharCountAttribute(typeof(T));
#endif

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerNullTerminatedAttribute : Attribute;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class InnerTerminatedByAttribute(char terminator) : Attribute {
  public char Terminator { get; } = terminator;
}

