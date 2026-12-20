using System;
using System.IO;
using System.Runtime.CompilerServices;

using schema.util.asserts;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T ReadNew<T>() where T : IBinaryDeserializable, new() {
    var value = new T();
#if NET8_0_OR_GREATER
    if (!typeof(T).IsValueType &&
        value is ISchemaSpanFastMutableReadable fast &&
        this.TryGetRemainingContiguousSpan(out var remaining)) {
      var sr = new SchemaSpanReader(
          remaining,
          this.currentEndianness_,
          this.isOppositeEndianness_);
      if (fast.TryReadFast(ref sr)) {
        this.AdvanceContiguousSpan(sr.Position);
        return value;
      }
      value = new T();
    }
#endif
    value.Read(this);
    return value;
  }

  public bool TryReadNew<T>(out T? value)
      where T : IBinaryDeserializable, new() {
    var originalPosition = this.Position;
    try {
      value = this.ReadNew<T>();
      return true;
    } catch (SchemaAssertionException) {
      this.Position = originalPosition;
      value = default;
      return false;
    } catch (Asserts.AssertionException) {
      this.Position = originalPosition;
      value = default;
      return false;
    } catch (EndOfStreamException) {
      this.Position = originalPosition;
      value = default;
      return false;
    } catch {
      this.Position = originalPosition;
      throw;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T[] ReadNews<T>(int length)
      where T : IBinaryDeserializable, new() {
    var array = new T[length];
    this.ReadNews<T>(array);
    return array;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadNews<T>(Span<T> dst)
      where T : IBinaryDeserializable, new() {
#if NET8_0_OR_GREATER
    if (!dst.IsEmpty &&
        !typeof(T).IsValueType &&
        typeof(ISchemaSpanFastMutableReadable).IsAssignableFrom(typeof(T))) {
      if (this.TryGetRemainingContiguousSpan(out var remaining)) {
        var sr = new SchemaSpanReader(
            remaining,
            this.currentEndianness_,
            this.isOppositeEndianness_);
        var ok = true;
        for (var i = 0; i < dst.Length; ++i) {
          var elem = new T();
          if (!((ISchemaSpanFastMutableReadable) elem).TryReadFast(ref sr)) {
            ok = false;
            break;
          }
          dst[i] = elem;
        }
        if (ok) {
          this.AdvanceContiguousSpan(sr.Position);
          return;
        }
      }
    }
#endif
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadNew<T>();
    }
  }

#if NET8_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T ReadNewStatic<T>() where T : IBinaryDeserializable<T>
    => T.ReadNew(this);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadNewsStatic<T>(Span<T> dst) where T : IBinaryDeserializable<T> {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = T.ReadNew(this);
    }
  }
#endif
}