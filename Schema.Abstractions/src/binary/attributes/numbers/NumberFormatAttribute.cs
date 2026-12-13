using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class NumberFormatAttribute : Attribute {
  public NumberFormatAttribute(NumberType numberType) {
    this.NumberType = numberType;
  }

  public NumberFormatAttribute(Type numberType) {
    this.NumberType = WireTypeConverter.ToNumberTypeOrUndefined(numberType);
  }

  public NumberType NumberType { get; }
}

#if NET7_0_OR_GREATER
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class NumberFormatAttribute<T>()
    : NumberFormatAttribute(typeof(T));
#endif