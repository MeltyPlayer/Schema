using System;
using System.IO;
using System.Runtime.CompilerServices;

using schema.util.asserts;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T ReadNew<T>() where T : IBinaryDeserializable, new() {
#if NET8_0_OR_GREATER
    if (!this.validationOptions_.ValidatePadding &&
        this.TryGetRemainingContiguousSpan(out var remaining)) {
      if (typeof(T).IsValueType) {
        if (SpanFastStaticReader<T>.TryReadFast is { } fastRead) {
          var sr = new SchemaSpanReader(
              remaining,
              this.currentEndianness_,
              this.isOppositeEndianness_,
              this.Position);
          if (fastRead(ref sr, out var fastVal)) {
            this.AdvanceContiguousSpan(sr.Position);
            return fastVal;
          }
        } else {
          var boxedVal = new T();
          if (boxedVal is ISchemaSpanFastMutableReadable boxedFast) {
            var sr = new SchemaSpanReader(
                remaining,
                this.currentEndianness_,
                this.isOppositeEndianness_,
                this.Position);
            if (boxedFast.TryReadFast(ref sr)) {
              this.AdvanceContiguousSpan(sr.Position);
              return (T) boxedFast;
            }
          }
        }
      } else {
        var classVal = new T();
        if (classVal is ISchemaSpanFastMutableReadable fast) {
          var sr = new SchemaSpanReader(
              remaining,
              this.currentEndianness_,
              this.isOppositeEndianness_,
              this.Position);
          if (fast.TryReadFast(ref sr)) {
            this.AdvanceContiguousSpan(sr.Position);
            return classVal;
          }
          classVal = new T();
        }
        classVal.Read(this);
        return classVal;
      }
    }
#endif
    var value = new T();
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
        !this.validationOptions_.ValidatePadding &&
        this.TryGetRemainingContiguousSpan(out var remaining)) {
      if (!typeof(T).IsValueType &&
          typeof(ISchemaSpanFastMutableReadable).IsAssignableFrom(typeof(T))) {
        var sr = new SchemaSpanReader(
            remaining,
            this.currentEndianness_,
            this.isOppositeEndianness_,
            this.Position);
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
      } else if (SpanFastStaticReader<T>.TryReadFast is { } fastRead) {
        var sr = new SchemaSpanReader(
            remaining,
            this.currentEndianness_,
            this.isOppositeEndianness_,
            this.Position);
        var ok = true;
        for (var i = 0; i < dst.Length; ++i) {
          if (!fastRead(ref sr, out dst[i])) {
            ok = false;
            break;
          }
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
  private delegate bool SpanReadFastDelegate<T>(ref SchemaSpanReader sr, out T value);

  private static class SpanFastStaticReader<T> {
    public static readonly SpanReadFastDelegate<T>? TryReadFast = Resolve_();

    private static SpanReadFastDelegate<T>? Resolve_() {
      var type = typeof(T);
      if ((!type.IsValueType && type.IsAbstract) || type.IsInterface) {
        return null;
      }

      var hasFastReadable = false;
      foreach (var iface in type.GetInterfaces()) {
        if (iface.IsGenericType &&
            iface.GetGenericTypeDefinition() == typeof(ISchemaSpanFastReadable<>) &&
            iface.GenericTypeArguments[0] == type) {
          hasFastReadable = true;
          break;
        }
      }
      if (!hasFastReadable) {
        return null;
      }

      var method = type.GetMethod(
          "TryReadFast",
          System.Reflection.BindingFlags.Public |
          System.Reflection.BindingFlags.Static |
          System.Reflection.BindingFlags.DeclaredOnly,
          null,
          [typeof(SchemaSpanReader).MakeByRefType(), type.MakeByRefType()],
          null);
      return method != null
          ? (SpanReadFastDelegate<T>) Delegate.CreateDelegate(
              typeof(SpanReadFastDelegate<T>),
              method)
          : null;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T ReadNewStatic<T>() where T : IBinaryDeserializable<T>
    => T.ReadNew(this);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadNewsStatic<T>(Span<T> dst) where T : IBinaryDeserializable<T> {
    if (!dst.IsEmpty &&
        !this.validationOptions_.ValidatePadding &&
        SpanFastStaticReader<T>.TryReadFast is { } fastRead &&
        this.TryGetRemainingContiguousSpan(out var remaining)) {
      var sr = new SchemaSpanReader(
          remaining,
          this.currentEndianness_,
          this.isOppositeEndianness_,
          this.Position);
      var ok = true;
      for (var i = 0; i < dst.Length; ++i) {
        if (!fastRead(ref sr, out dst[i])) {
          ok = false;
          break;
        }
      }
      if (ok) {
        this.AdvanceContiguousSpan(sr.Position);
        return;
      }
    }

    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = T.ReadNew(this);
    }
  }
#endif
}