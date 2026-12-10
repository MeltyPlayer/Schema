using System;


namespace schema.binary;

public readonly struct WriterLabel(int id) : IEquatable<WriterLabel> {
  public int Id { get; } = id;

  public bool IsValid => this.Id >= 0;
  public static WriterLabel Invalid => new(-1);

  public bool Equals(WriterLabel other) => this.Id == other.Id;
  public override bool Equals(object? obj) => obj is WriterLabel other && this.Equals(other);
  public override int GetHashCode() => this.Id;
  public static bool operator ==(WriterLabel left, WriterLabel right) => left.Equals(right);
  public static bool operator !=(WriterLabel left, WriterLabel right) => !left.Equals(right);
}

public readonly struct WriterPatch(int id) : IEquatable<WriterPatch> {
  public int Id { get; } = id;

  public bool IsValid => this.Id >= 0;
  public static WriterPatch Invalid => new(-1);

  public bool Equals(WriterPatch other) => this.Id == other.Id;
  public override bool Equals(object? obj) => obj is WriterPatch other && this.Equals(other);
  public override int GetHashCode() => this.Id;
  public static bool operator ==(WriterPatch left, WriterPatch right) => left.Equals(right);
  public static bool operator !=(WriterPatch left, WriterPatch right) => !left.Equals(right);
}

public readonly struct SharedWriteHandle(int id) : IEquatable<SharedWriteHandle> {
  public int Id { get; } = id;

  public bool IsValid => this.Id >= 0;
  public static SharedWriteHandle Invalid => new(-1);

  public bool Equals(SharedWriteHandle other) => this.Id == other.Id;
  public override bool Equals(object? obj) => obj is SharedWriteHandle other && this.Equals(other);
  public override int GetHashCode() => this.Id;
  public static bool operator ==(SharedWriteHandle left, SharedWriteHandle right) => left.Equals(right);
  public static bool operator !=(SharedWriteHandle left, SharedWriteHandle right) => !left.Equals(right);
}

