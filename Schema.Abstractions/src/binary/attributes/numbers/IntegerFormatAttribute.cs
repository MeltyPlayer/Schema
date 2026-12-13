using System;


namespace schema.binary.attributes;

[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class IntegerFormatAttribute : Attribute {
  public IntegerFormatAttribute(IntegerType integerType) {
    this.IntegerType = integerType;
  }

  public IntegerFormatAttribute(Type integerType) {
    this.IntegerType = WireTypeConverter.ToIntegerTypeOrUndefined(integerType);
  }

  public IntegerFormatAttribute(string widthMemberName) {
    this.IntegerType = IntegerType.Undefined;
    this.WidthMemberName = widthMemberName;
  }

  public IntegerType IntegerType { get; }
  public string? WidthMemberName { get; }
}

#if NET7_0_OR_GREATER
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class IntegerFormatAttribute<T>()
    : IntegerFormatAttribute(typeof(T));
#endif