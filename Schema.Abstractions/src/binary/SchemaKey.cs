using System;
using System.Runtime.CompilerServices;


namespace schema.binary;

public readonly struct SchemaKey : IEquatable<SchemaKey> {
  private readonly string? stringKey_;
  private readonly Type? enumType_;
  private readonly ulong enumBits_;

  private SchemaKey(string? stringKey, Type? enumType, ulong enumBits) {
    this.stringKey_ = stringKey;
    this.enumType_ = enumType;
    this.enumBits_ = enumBits;
  }

  public bool IsEmpty => this.stringKey_ == null && this.enumType_ == null;
  public bool IsString => this.stringKey_ != null;
  public bool IsEnum => this.enumType_ != null;

  public string? StringKey => this.stringKey_;
  public Type? EnumType => this.enumType_;
  public ulong EnumBits => this.enumBits_;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static SchemaKey From(string key) {
    if (string.IsNullOrWhiteSpace(key)) {
      throw new ArgumentException(
          "Schema key cannot be null or whitespace.",
          nameof(key));
    }

    return new SchemaKey(key, null, 0);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static unsafe SchemaKey From<TEnum>(TEnum key)
      where TEnum : unmanaged, Enum {
    ulong bits = sizeof(TEnum) switch {
        1 => *(byte*) &key,
        2 => *(ushort*) &key,
        4 => *(uint*) &key,
        8 => *(ulong*) &key,
        _ => throw new NotSupportedException(
            $"Unsupported enum underlying size {sizeof(TEnum)} for '{typeof(TEnum)}'.")
    };
    return new SchemaKey(null, typeof(TEnum), bits);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool Equals(SchemaKey other) {
    if (this.stringKey_ != null || other.stringKey_ != null) {
      return StringComparer.Ordinal.Equals(this.stringKey_, other.stringKey_);
    }

    return this.enumType_ == other.enumType_ &&
           this.enumBits_ == other.enumBits_;
  }

  public override bool Equals(object? obj)
    => obj is SchemaKey other && this.Equals(other);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public override int GetHashCode() {
    if (this.stringKey_ != null) {
      return StringComparer.Ordinal.GetHashCode(this.stringKey_);
    }

    if (this.enumType_ == null) {
      return 0;
    }

    unchecked {
      var hash = this.enumType_.GetHashCode();
      hash = (hash * 397) ^ this.enumBits_.GetHashCode();
      return hash;
    }
  }

  public static bool operator ==(SchemaKey left, SchemaKey right)
    => left.Equals(right);

  public static bool operator !=(SchemaKey left, SchemaKey right)
    => !left.Equals(right);

  public string FormatForMessage() {
    if (this.stringKey_ != null) {
      return $"'{this.stringKey_}'";
    }

    if (this.enumType_ == null) {
      return "(default)";
    }

    object enumValue = Type.GetTypeCode(this.enumType_) switch {
        TypeCode.SByte => unchecked((sbyte) this.enumBits_),
        TypeCode.Byte => unchecked((byte) this.enumBits_),
        TypeCode.Int16 => unchecked((short) this.enumBits_),
        TypeCode.UInt16 => unchecked((ushort) this.enumBits_),
        TypeCode.Int32 => unchecked((int) this.enumBits_),
        TypeCode.UInt32 => unchecked((uint) this.enumBits_),
        TypeCode.Int64 => unchecked((long) this.enumBits_),
        TypeCode.UInt64 => this.enumBits_,
        _ => this.enumBits_,
    };
    var formatted = Enum.ToObject(this.enumType_, enumValue).ToString();
    return $"{this.enumType_.Name}.{formatted}";
  }

  public override string ToString()
    => this.stringKey_ ?? (this.enumType_ != null ? this.FormatForMessage() : string.Empty);
}

