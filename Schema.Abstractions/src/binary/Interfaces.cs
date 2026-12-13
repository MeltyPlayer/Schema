using System;

namespace schema.binary;

public interface IBinary { }

public interface IBinaryBlittable : IBinary { }

public delegate byte[] BinaryTransformHandler(ReadOnlySpan<byte> bytes);

public interface IBinaryTransform {
  byte[] Decode(ReadOnlySpan<byte> encoded);
  byte[] Encode(ReadOnlySpan<byte> decoded);
}

public interface IBinaryConverter<T> {
  T Read(IBinaryReader br);
  void Write(IBinaryWriter bw, T value);
}

public interface IBinarySerializable : IBinary {
  void Write(IBinaryWriter bw);
}

public interface IBinaryDeserializable : IBinary {
  void Read(IBinaryReader br);
}

public interface IBinaryConvertible
    : IBinarySerializable,
      IBinaryDeserializable { }

#if NET7_0_OR_GREATER
public interface IBinaryDeserializable<TSelf> : IBinary
    where TSelf : IBinaryDeserializable<TSelf> {
  static abstract TSelf ReadNew(IBinaryReader br);
}

public interface IBinaryConvertible<TSelf>
    : IBinarySerializable,
      IBinaryDeserializable<TSelf>
    where TSelf : IBinaryConvertible<TSelf> { }
#endif