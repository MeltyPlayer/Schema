using System;
using System.Globalization;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.time;

/// <summary>
///   Unsigned 32-bit Unix timestamp (seconds since 1970-01-01T00:00:00Z).
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct UnixTimestamp32
    : IBinaryConvertible,
      IEquatable<UnixTimestamp32>,
      IComparable<UnixTimestamp32> {
  public uint Seconds { get; set; }

  public UnixTimestamp32(uint seconds) {
    this.Seconds = seconds;
  }

  public static UnixTimestamp32 FromDateTimeOffset(DateTimeOffset value) {
    var seconds = value.ToUnixTimeSeconds();
    if (seconds is < 0 or > uint.MaxValue) {
      throw new ArgumentOutOfRangeException(
          nameof(value),
          value,
          "UnixTimestamp32 only represents UTC seconds in [0, uint.MaxValue].");
    }
    return new((uint) seconds);
  }

  public static UnixTimestamp32 FromDateTime(DateTime value) {
    var utc = value.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
        : value.ToUniversalTime();
    return FromDateTimeOffset(new DateTimeOffset(utc));
  }

  public DateTimeOffset ToDateTimeOffset()
    => DateTimeOffset.FromUnixTimeSeconds(this.Seconds);

  public DateTime ToDateTimeUtc() => this.ToDateTimeOffset().UtcDateTime;

  public bool Equals(UnixTimestamp32 other) => this.Seconds == other.Seconds;
  public override bool Equals(object? obj)
    => obj is UnixTimestamp32 other && this.Equals(other);
  public override int GetHashCode() => this.Seconds.GetHashCode();
  public int CompareTo(UnixTimestamp32 other) => this.Seconds.CompareTo(other.Seconds);

  public override string ToString()
    => this.ToDateTimeOffset().ToString("O", CultureInfo.InvariantCulture);

  public static bool operator ==(UnixTimestamp32 left, UnixTimestamp32 right) => left.Equals(right);
  public static bool operator !=(UnixTimestamp32 left, UnixTimestamp32 right) => !left.Equals(right);
  public static bool operator <(UnixTimestamp32 left, UnixTimestamp32 right) => left.Seconds < right.Seconds;
  public static bool operator >(UnixTimestamp32 left, UnixTimestamp32 right) => left.Seconds > right.Seconds;
  public static bool operator <=(UnixTimestamp32 left, UnixTimestamp32 right) => left.Seconds <= right.Seconds;
  public static bool operator >=(UnixTimestamp32 left, UnixTimestamp32 right) => left.Seconds >= right.Seconds;
}
