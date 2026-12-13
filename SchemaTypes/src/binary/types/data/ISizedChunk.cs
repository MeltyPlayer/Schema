namespace schema.binary.types.data;

public interface ISizedChunk<T> : IBinaryConvertible
    where T : IBinaryConvertible {
  T Data { get; }
}

