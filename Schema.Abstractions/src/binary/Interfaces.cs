using System;
using System.Buffers;

namespace schema.binary;

public interface IBinary { }

public delegate void BinaryTransformHandler(
    ReadOnlySpan<byte> input,
    IBufferWriter<byte> output);

public interface IBinaryTransform {
  void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded);
  void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded);
}

public interface IBinaryConverter<T> {
  T Read(IBinaryReader br);
  void Write(IBinaryWriter bw, T value);
}

public interface ISchemaPointerResolver<in TAddress> {
  bool TryOpenReaderAt(TAddress address, out IBinaryReader? reader);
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