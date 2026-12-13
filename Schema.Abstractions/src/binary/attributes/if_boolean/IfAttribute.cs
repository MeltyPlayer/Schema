using System;


namespace schema.binary.attributes;

/// <summary>
///   Reads and writes an immediate flag value before a nullable member to indicate whether it is present (<c>!= 0</c>) or <c>null</c> (<c>0</c>).
/// </summary>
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
/// <inheritdoc cref="IfAttribute"/>
/// <typeparam name="T">The wire integer type used for the immediate presence flag.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class IfAttribute<T>()
    : IfAttribute(typeof(T));
#endif

