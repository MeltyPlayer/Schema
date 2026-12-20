#if NET8_0_OR_GREATER
namespace schema.binary;

public interface ISchemaSpanFastWritable {
  int? FastStaticByteSize { get; }
  void WriteFast(ref SchemaSpanWriter sw);
}

public interface ISchemaSpanFastMutableReadable {
  bool TryReadFast(ref SchemaSpanReader sr);
}

public interface ISchemaSpanFastReadable<TSelf>
    where TSelf : ISchemaSpanFastReadable<TSelf> {
  static abstract bool TryReadFast(ref SchemaSpanReader sr, out TSelf value);
}
#endif

