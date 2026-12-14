namespace schema.binary.types.data;

public interface IMagicChunk<T> : IBinaryConvertible
    where T : IBinaryConvertible {
  string Magic { get; }
  T Data { get; }
}

