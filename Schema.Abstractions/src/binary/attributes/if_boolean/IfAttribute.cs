using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class IfAttribute : Attribute {
  public IfAttribute(IntegerType booleanType) {
    this.ImmediateBooleanType = booleanType;
  }

  public IfAttribute(Type booleanType) {
    this.ImmediateBooleanType =
        WireTypeConverter.ToIntegerTypeOrUndefined(booleanType);
  }

  public IfSourceType SourceType => IfSourceType.ImmediateValue;
  public IntegerType ImmediateBooleanType { get; }
}

#if NET7_0_OR_GREATER
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class IfAttribute<T>()
    : IfAttribute(typeof(T));
#endif

