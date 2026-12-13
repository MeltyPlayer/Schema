using System;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.time;

/// <summary>
///   Signed 64-bit Unix timestamp (seconds since 1970-01-01T00:00:00Z).
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct UnixTimestamp64
    : IBinaryConvertible,
      IBinaryBlittable,
      IEquatable<UnixTimestamp64>,
      IComparable<UnixTimestamp64> {
  public long Seconds { get; set; }

  public UnixTimestamp64(long seconds) {
    this.Seconds = seconds;
  }

  public static UnixTimestamp64 FromDateTimeOffset(DateTimeOffset value)
    => new(value.ToUnixTimeSeconds());

  public static UnixTimestamp64 FromDateTime(DateTime value) {
    var utc = value.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
        : value.ToUniversalTime();
    return FromDateTimeOffset(new DateTimeOffset(utc));
  }

  public static UnixTimestamp64 FromMilliseconds(long unixTimeMilliseconds)
    => new(DateTimeOffset.FromUnixTimeMilliseconds(unixTimeMilliseconds).ToUnixTimeSeconds());

  public DateTimeOffset ToDateTimeOffset()
    => DateTimeOffset.FromUnixTimeSeconds(this.Seconds);

  public DateTime ToDateTimeUtc() => this.ToDateTimeOffset().UtcDateTime;

  public long ToUnixTimeMilliseconds()
    => this.ToDateTimeOffset().ToUnixTimeMilliseconds();

  public bool Equals(UnixTimestamp64 other) => this.Seconds == other.Seconds;
  public override bool Equals(object? obj)
    => obj is UnixTimestamp64 other && this.Equals(other);
  public override int GetHashCode() => this.Seconds.GetHashCode();
  public int CompareTo(UnixTimestamp64 other) => this.Seconds.CompareTo(other.Seconds);

  public override string ToString() => this.ToDateTimeOffset().ToString("O");

  public static bool operator ==(UnixTimestamp64 left, UnixTimestamp64 right) => left.Equals(right);
  public static bool operator !=(UnixTimestamp64 left, UnixTimestamp64 right) => !left.Equals(right);
  public static bool operator <(UnixTimestamp64 left, UnixTimestamp64 right) => left.Seconds < right.Seconds;
  public static bool operator >(UnixTimestamp64 left, UnixTimestamp64 right) => left.Seconds > right.Seconds;
  public static bool operator <=(UnixTimestamp64 left, UnixTimestamp64 right) => left.Seconds <= right.Seconds;
  public static bool operator >=(UnixTimestamp64 left, UnixTimestamp64 right) => left.Seconds >= right.Seconds;
}
