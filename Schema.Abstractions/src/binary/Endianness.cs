using System;


namespace schema.binary;

/// <summary>
///   Indicates which scope level provided the active byte order.
/// </summary>
public enum EndiannessSource {
  Stream,
  Container,
  Member
}

/// <summary>
///   Specifies the byte order used to read and write multi-byte binary values.
/// </summary>
public enum Endianness {
  BigEndian,
  LittleEndian,
}

public static class EndiannessUtil {
  public static Endianness SystemEndianness
    => BitConverter.IsLittleEndian
        ? Endianness.LittleEndian
        : Endianness.BigEndian;

  public static bool MatchesSystem(this Endianness endianness)
    => endianness == SystemEndianness;

  public static Endianness GetOpposite(this Endianness endianness)
    => endianness switch {
        Endianness.BigEndian    => Endianness.LittleEndian,
        Endianness.LittleEndian => Endianness.BigEndian,
        _                       => throw new ArgumentOutOfRangeException(nameof(endianness), endianness, null),
    };
}

public interface IEndiannessStack {
  Endianness Endianness { get; }

  bool IsOppositeEndiannessOfSystem { get; }

  void PushContainerEndianness(Endianness endianness);
  void PushMemberEndianness(Endianness endianness);
  void PopEndianness();
}

