using System;


namespace schema.binary;

public readonly struct WriterLabel : IEquatable<WriterLabel> {
  private readonly int idPlusOne_;

  public WriterLabel(int id) {
    this.idPlusOne_ = id < 0 ? 0 : checked(id + 1);
  }

  public int Id => this.idPlusOne_ - 1;

  public bool IsValid => this.Id >= 0;
  public static WriterLabel Invalid => default;

  public bool Equals(WriterLabel other) => this.Id == other.Id;
  public override bool Equals(object? obj) => obj is WriterLabel other && this.Equals(other);
  public override int GetHashCode() => this.Id;
  public static bool operator ==(WriterLabel left, WriterLabel right) => left.Equals(right);
  public static bool operator !=(WriterLabel left, WriterLabel right) => !left.Equals(right);
}

public readonly struct WriterPatch : IEquatable<WriterPatch> {
  private readonly int idPlusOne_;

  public WriterPatch(int id) {
    this.idPlusOne_ = id < 0 ? 0 : checked(id + 1);
  }

  public int Id => this.idPlusOne_ - 1;

  public bool IsValid => this.Id >= 0;
  public static WriterPatch Invalid => default;

  public bool Equals(WriterPatch other) => this.Id == other.Id;
  public override bool Equals(object? obj) => obj is WriterPatch other && this.Equals(other);
  public override int GetHashCode() => this.Id;
  public static bool operator ==(WriterPatch left, WriterPatch right) => left.Equals(right);
  public static bool operator !=(WriterPatch left, WriterPatch right) => !left.Equals(right);
}

public readonly struct SharedWriteHandle : IEquatable<SharedWriteHandle> {
  private readonly int idPlusOne_;

  public SharedWriteHandle(int id) {
    this.idPlusOne_ = id < 0 ? 0 : checked(id + 1);
  }

  public int Id => this.idPlusOne_ - 1;

  public bool IsValid => this.Id >= 0;
  public static SharedWriteHandle Invalid => default;

  public bool Equals(SharedWriteHandle other) => this.Id == other.Id;
  public override bool Equals(object? obj) => obj is SharedWriteHandle other && this.Equals(other);
  public override int GetHashCode() => this.Id;
  public static bool operator ==(SharedWriteHandle left, SharedWriteHandle right) => left.Equals(right);
  public static bool operator !=(SharedWriteHandle left, SharedWriteHandle right) => !left.Equals(right);
}

