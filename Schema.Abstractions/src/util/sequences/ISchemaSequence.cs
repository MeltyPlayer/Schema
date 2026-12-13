using System.Collections.Generic;

using schema.binary;


namespace schema.util.sequences;

public interface IReadOnlySchemaSequence<out TSelf, out T>
    : IEnumerable<T>, IBinaryConvertible
    where TSelf : IReadOnlySchemaSequence<TSelf, T> {
  T GetDefault();

  int Count { get; }
  T this[int index] { get; }

  TSelf CloneWithNewLength(int newLength);
}

public interface IConstLengthSchemaSequence<out TSelf, T>
    : IReadOnlySchemaSequence<TSelf, T> where TSelf : IReadOnlySchemaSequence<TSelf, T> {
  new T this[int index] { get; set; }
}

public interface ISchemaSequence<out TSelf, T> : IConstLengthSchemaSequence<TSelf, T>
    where TSelf : ISchemaSequence<TSelf, T> {
  void Clear();
  void ResizeInPlace(int newLength);
}