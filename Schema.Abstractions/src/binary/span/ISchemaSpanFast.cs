#if NET8_0_OR_GREATER
using System;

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

public interface ISchemaSpanReaderSource {
  bool CanUseSpanFastPath { get; }
  bool TryGetRemainingContiguousSpan(out ReadOnlySpan<byte> remaining);
  void AdvanceContiguousSpan(int consumed);
  Endianness Endianness { get; }
  bool IsOppositeEndiannessOfSystem { get; }
  long Position { get; }
}
#endif

