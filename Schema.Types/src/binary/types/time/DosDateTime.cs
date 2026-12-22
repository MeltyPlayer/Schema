using System;
using System.Globalization;
using System.Runtime.InteropServices;

using schema.binary.attributes;


namespace schema.binary.types.time;

/// <summary>
///   Packed 4-byte MS-DOS / FAT timestamp (<see cref="DosTime"/> followed by <see cref="DosDate"/>).
/// </summary>
[BinarySchema]
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public partial struct DosDateTime
    : IBinaryConvertible,
      IEquatable<DosDateTime> {
  public ushort DosTime { get; set; }
  public ushort DosDate { get; set; }

  public DosDateTime(ushort dosTime, ushort dosDate) {
    this.DosTime = dosTime;
    this.DosDate = dosDate;
  }

  public static DosDateTime FromDateTime(DateTime value) {
    if (value.Year < 1980 || value.Year > 2107) {
      throw new ArgumentOutOfRangeException(
          nameof(value),
          "DOS timestamps only support years 1980 through 2107.");
    }

    var dosTime = (ushort) (((value.Hour & 0x1F) << 11) |
                            ((value.Minute & 0x3F) << 5) |
                            ((value.Second >> 1) & 0x1F));
    var dosDate = (ushort) ((((value.Year - 1980) & 0x7F) << 9) |
                            ((value.Month & 0x0F) << 5) |
                            (value.Day & 0x1F));
    return new DosDateTime(dosTime, dosDate);
  }

  public bool TryToDateTime(out DateTime result) {
    var year = ((this.DosDate >> 9) & 0x7F) + 1980;
    var month = (this.DosDate >> 5) & 0x0F;
    var day = this.DosDate & 0x1F;
    var hour = (this.DosTime >> 11) & 0x1F;
    var minute = (this.DosTime >> 5) & 0x3F;
    var second = (this.DosTime & 0x1F) * 2;

    if (month < 1 || month > 12 ||
        day < 1 || day > DateTime.DaysInMonth(year, month) ||
        hour > 23 || minute > 59 || second > 59) {
      result = default;
      return false;
    }

    result = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);
    return true;
  }

  public DateTime ToDateTime()
    => this.TryToDateTime(out var dt)
        ? dt
        : throw new InvalidOperationException(
            $"Invalid packed MS-DOS date/time: date=0x{this.DosDate:X4}, time=0x{this.DosTime:X4}.");

  public bool Equals(DosDateTime other)
    => this.DosTime == other.DosTime && this.DosDate == other.DosDate;

  public override bool Equals(object? obj)
    => obj is DosDateTime other && this.Equals(other);

  public override int GetHashCode()
    => unchecked((this.DosDate << 16) | this.DosTime);

  public override string ToString()
    => this.TryToDateTime(out var dt)
        ? dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
        : $"DosDateTime(0x{this.DosTime:X4}, 0x{this.DosDate:X4})";

  public static bool operator ==(DosDateTime left, DosDateTime right) => left.Equals(right);
  public static bool operator !=(DosDateTime left, DosDateTime right) => !left.Equals(right);
}
