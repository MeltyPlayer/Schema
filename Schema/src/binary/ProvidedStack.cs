using System;
using System.Collections.Generic;

using schema.util.asserts;

namespace schema.binary;

internal sealed class ProvidedNode(
    object value,
    Type? exportedType,
    ProvidedNode? next) {
  public object Value { get; } = value;
  public Type? ExportedType { get; } = exportedType;
  public ProvidedNode? Next { get; } = next;
}

internal sealed class ProvidedStack {
  private ProvidedNode? head_;

  public ProvidedNode? Head => this.head_;

  public void Push(object value, Type? exportedType = null) {
    Asserts.Nonnull(value);
    if (exportedType != null && !exportedType.IsInstanceOfType(value)) {
      throw new ArgumentException(
          $"Value of type '{value.GetType()}' is not assignable to exported type '{exportedType}'.",
          nameof(exportedType));
    }

    this.head_ = new ProvidedNode(value, exportedType, this.head_);
  }

  public ProvidedNode? SwapHead(ProvidedNode? newHead) {
    var prev = this.head_;
    this.head_ = newHead;
    return prev;
  }

  public void Pop() {
    Asserts.Nonnull(this.head_, "Cannot pop from an empty provided stack.");
    this.head_ = this.head_!.Next;
  }

  public void Clear() => this.head_ = null;

  public bool TryGet<T>(out T? value) {
    for (var node = this.head_; node != null; node = node.Next) {
      if (node.ExportedType != null &&
          !typeof(T).IsAssignableFrom(node.ExportedType)) {
        continue;
      }

      if (node.Value is T typed) {
        value = typed;
        return true;
      }
    }

    value = default;
    return false;
  }

  public T Get<T>() {
    if (this.TryGet<T>(out var value)) {
      return value!;
    }

    var activeTypes = new List<string>();
    for (var node = this.head_; node != null; node = node.Next) {
      activeTypes.Add(
          node.ExportedType != null
              ? $"{node.Value.GetType().FullName} (as {node.ExportedType.FullName})"
              : node.Value.GetType().FullName!);
    }

    var available = activeTypes.Count > 0
        ? string.Join(", ", activeTypes)
        : "(none)";
    throw new InvalidOperationException(
        $"No provided value of type '{typeof(T).FullName}' is active in the current scope. Active provided values: {available}.");
  }
}

