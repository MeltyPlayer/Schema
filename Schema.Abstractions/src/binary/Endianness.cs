using System;


namespace schema.binary;

public enum EndiannessSource {
  STREAM,
  CONTAINER,
  MEMBER
}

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
    };
}

public interface IEndiannessStack {
  Endianness Endianness { get; }

  bool IsOppositeEndiannessOfSystem { get; }

  void PushContainerEndianness(Endianness endianness);
  void PushMemberEndianness(Endianness endianness);
  void PopEndianness();
}

