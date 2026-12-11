using System.Collections.Generic;

using schema.binary;


namespace schema.util.sequences;

public interface IReadOnlyElements<out TSelf, out T>
    : IEnumerable<T>, IBinaryConvertible
    where TSelf : IReadOnlyElements<TSelf, T> {
  T GetDefault();

  int Count { get; }
  T this[int index] { get; }

  TSelf CloneWithNewLength(int newLength);
}

public interface IConstLengthElements<out TSelf, T>
    : IReadOnlyElements<TSelf, T> where TSelf : IReadOnlyElements<TSelf, T> {
  new T this[int index] { get; set; }
}

public interface IElements<out TSelf, T> : IConstLengthElements<TSelf, T>
    where TSelf : IElements<TSelf, T> {
  void Clear();
  void ResizeInPlace(int newLength);
}