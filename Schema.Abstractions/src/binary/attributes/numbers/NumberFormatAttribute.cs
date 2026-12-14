using System;


namespace schema.binary.attributes;

/// <summary>
///   Overrides the binary wire numeric format used when reading and writing a numeric member, <c>Vector2</c>, <c>Vector3</c>, <c>Vector4</c>, or <c>Quaternion</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class NumberFormatAttribute : Attribute {
  public NumberFormatAttribute(NumberType numberType) {
    this.NumberType = numberType;
  }

  public NumberFormatAttribute(Type numberType) {
    this.NumberType = WireTypeConverter.ToNumberTypeOrUndefined(numberType);
  }

  public NumberFormatAttribute(string formatMemberName) {
    this.NumberType = NumberType.Undefined;
    this.FormatMemberName = formatMemberName;
  }

  public NumberType NumberType { get; }
  public string? FormatMemberName { get; }
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="NumberFormatAttribute"/>
/// <typeparam name="T">The wire numeric type used for reading and writing.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class NumberFormatAttribute<T>()
    : NumberFormatAttribute(typeof(T));
#endif