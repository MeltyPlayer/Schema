#if NET8_0_OR_GREATER
using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace schema.binary;

public ref struct SchemaSpanReader {
  private readonly ReadOnlySpan<byte> span_;
  private int pos_;
  private readonly long basePosition_;
  private Endianness endianness_;
  private bool isOppositeEndianness_;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public SchemaSpanReader(
      ReadOnlySpan<byte> span,
      Endianness? endianness = null,
      long basePosition = 0) {
    this.span_ = span;
    this.pos_ = 0;
    this.basePosition_ = basePosition;
    var hostEndian = BitConverter.IsLittleEndian
        ? Endianness.LittleEndian
        : Endianness.BigEndian;
    this.endianness_ = endianness ?? hostEndian;
    this.isOppositeEndianness_ = this.endianness_ != hostEndian;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public SchemaSpanReader(
      ReadOnlySpan<byte> span,
      Endianness endianness,
      bool isOppositeEndianness,
      long basePosition = 0) {
    this.span_ = span;
    this.pos_ = 0;
    this.basePosition_ = basePosition;
    this.endianness_ = endianness;
    this.isOppositeEndianness_ = isOppositeEndianness;
  }

  public int Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    readonly get => this.pos_;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => this.pos_ = value;
  }

  public readonly long StreamPosition {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.basePosition_ + this.pos_;
  }

  public readonly int Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.span_.Length;
  }

  public readonly int Remaining {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.span_.Length - this.pos_;
  }

  public readonly bool Eof {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.pos_ >= this.span_.Length;
  }

  public readonly Endianness Endianness {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.endianness_;
  }

  public readonly bool IsOppositeEndiannessOfSystem {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.isOppositeEndianness_;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetEndianness(Endianness endianness) {
    this.endianness_ = endianness;
    var hostEndian = BitConverter.IsLittleEndian
        ? Endianness.LittleEndian
        : Endianness.BigEndian;
    this.isOppositeEndianness_ = endianness != hostEndian;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryConsumeSpan(int byteCount, out ReadOnlySpan<byte> slice) {
    var pos = this.pos_;
    if ((uint) byteCount > (uint) (this.span_.Length - pos)) {
      slice = default;
      return false;
    }

    slice = MemoryMarshal.CreateReadOnlySpan(
        ref Unsafe.Add(ref MemoryMarshal.GetReference(this.span_), pos),
        byteCount);
    this.pos_ = pos + byteCount;
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TrySkip(int byteCount) {
    var pos = this.pos_;
    if ((uint) byteCount > (uint) (this.span_.Length - pos)) {
      return false;
    }

    this.pos_ = pos + byteCount;
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryAlign(uint amt) {
    if (amt == 0) {
      ThrowAlignZero_();
    }
    if (amt == 1) {
      return true;
    }

    var pos = this.basePosition_ + this.pos_;
    int delta;
    if ((amt & (amt - 1)) == 0) {
      delta = (int) ((-pos) & (amt - 1));
    } else {
      var rem = pos % amt;
      if (rem < 0) {
        rem += amt;
      }
      delta = rem != 0 ? checked((int) (amt - rem)) : 0;
    }
    return delta == 0 || this.TrySkip(delta);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private static void ThrowAlignZero_()
    => throw new ArgumentOutOfRangeException("amt", "Alignment must be positive.");

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadBools(scoped Span<bool> dst) {
    if (dst.IsEmpty) {
      return true;
    }

    if (!this.TryConsumeSpan(dst.Length, out var src)) {
      return false;
    }

    if (!src.ContainsAnyExcept((byte) 0, (byte) 1)) {
      src.CopyTo(MemoryMarshal.AsBytes(dst));
      return true;
    }

    for (var i = 0; i < src.Length; ++i) {
      dst[i] = src[i] != 0;
    }
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryAssertBytes(ReadOnlySpan<byte> expected)
    => this.TryConsumeSpan(expected.Length, out var actual) &&
       actual.SequenceEqual(expected);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static byte ReadByte(ReadOnlySpan<byte> s, int offset)
    => Unsafe.Add(ref MemoryMarshal.GetReference(s), offset);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static sbyte ReadSByte(ReadOnlySpan<byte> s, int offset)
    => unchecked((sbyte) Unsafe.Add(ref MemoryMarshal.GetReference(s), offset));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static short ReadInt16(ReadOnlySpan<byte> s, int offset, bool reverse) {
    var v = Unsafe.ReadUnaligned<short>(
        ref Unsafe.Add(ref MemoryMarshal.GetReference(s), offset));
    return reverse ? BinaryPrimitives.ReverseEndianness(v) : v;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static ushort ReadUInt16(ReadOnlySpan<byte> s, int offset, bool reverse) {
    var v = Unsafe.ReadUnaligned<ushort>(
        ref Unsafe.Add(ref MemoryMarshal.GetReference(s), offset));
    return reverse ? BinaryPrimitives.ReverseEndianness(v) : v;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static uint ReadUInt24(ReadOnlySpan<byte> s, int offset, bool reverse) {
    ref var r = ref Unsafe.Add(ref MemoryMarshal.GetReference(s), offset);
    uint b0 = r;
    uint b1 = Unsafe.Add(ref r, 1);
    uint b2 = Unsafe.Add(ref r, 2);
    var isLittleWire = BitConverter.IsLittleEndian ^ reverse;
    return isLittleWire
        ? (b0 | (b1 << 8) | (b2 << 16))
        : ((b0 << 16) | (b1 << 8) | b2);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static int ReadInt32(ReadOnlySpan<byte> s, int offset, bool reverse) {
    var v = Unsafe.ReadUnaligned<int>(
        ref Unsafe.Add(ref MemoryMarshal.GetReference(s), offset));
    return reverse ? BinaryPrimitives.ReverseEndianness(v) : v;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static uint ReadUInt32(ReadOnlySpan<byte> s, int offset, bool reverse) {
    var v = Unsafe.ReadUnaligned<uint>(
        ref Unsafe.Add(ref MemoryMarshal.GetReference(s), offset));
    return reverse ? BinaryPrimitives.ReverseEndianness(v) : v;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static long ReadInt64(ReadOnlySpan<byte> s, int offset, bool reverse) {
    var v = Unsafe.ReadUnaligned<long>(
        ref Unsafe.Add(ref MemoryMarshal.GetReference(s), offset));
    return reverse ? BinaryPrimitives.ReverseEndianness(v) : v;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static ulong ReadUInt64(ReadOnlySpan<byte> s, int offset, bool reverse) {
    var v = Unsafe.ReadUnaligned<ulong>(
        ref Unsafe.Add(ref MemoryMarshal.GetReference(s), offset));
    return reverse ? BinaryPrimitives.ReverseEndianness(v) : v;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static float ReadSingle(ReadOnlySpan<byte> s, int offset, bool reverse) {
    var raw = Unsafe.ReadUnaligned<uint>(
        ref Unsafe.Add(ref MemoryMarshal.GetReference(s), offset));
    if (reverse) {
      raw = BinaryPrimitives.ReverseEndianness(raw);
    }
    return BitConverter.UInt32BitsToSingle(raw);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static double ReadDouble(ReadOnlySpan<byte> s, int offset, bool reverse) {
    var raw = Unsafe.ReadUnaligned<ulong>(
        ref Unsafe.Add(ref MemoryMarshal.GetReference(s), offset));
    if (reverse) {
      raw = BinaryPrimitives.ReverseEndianness(raw);
    }
    return BitConverter.UInt64BitsToDouble(raw);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadByte(out byte value) {
    if (!this.TryConsumeSpan(1, out var s)) {
      value = 0;
      return false;
    }
    value = ReadByte(s, 0);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadSByte(out sbyte value) {
    if (!this.TryConsumeSpan(1, out var s)) {
      value = 0;
      return false;
    }
    value = ReadSByte(s, 0);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadInt16(out short value) {
    if (!this.TryConsumeSpan(2, out var s)) {
      value = 0;
      return false;
    }
    value = ReadInt16(s, 0, this.isOppositeEndianness_);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadUInt16(out ushort value) {
    if (!this.TryConsumeSpan(2, out var s)) {
      value = 0;
      return false;
    }
    value = ReadUInt16(s, 0, this.isOppositeEndianness_);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadUInt24(out uint value) {
    if (!this.TryConsumeSpan(3, out var s)) {
      value = 0;
      return false;
    }
    value = ReadUInt24(s, 0, this.isOppositeEndianness_);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadInt32(out int value) {
    if (!this.TryConsumeSpan(4, out var s)) {
      value = 0;
      return false;
    }
    value = ReadInt32(s, 0, this.isOppositeEndianness_);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadUInt32(out uint value) {
    if (!this.TryConsumeSpan(4, out var s)) {
      value = 0;
      return false;
    }
    value = ReadUInt32(s, 0, this.isOppositeEndianness_);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadInt64(out long value) {
    if (!this.TryConsumeSpan(8, out var s)) {
      value = 0;
      return false;
    }
    value = ReadInt64(s, 0, this.isOppositeEndianness_);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadUInt64(out ulong value) {
    if (!this.TryConsumeSpan(8, out var s)) {
      value = 0;
      return false;
    }
    value = ReadUInt64(s, 0, this.isOppositeEndianness_);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadSingle(out float value) {
    if (!this.TryConsumeSpan(4, out var s)) {
      value = 0;
      return false;
    }
    value = ReadSingle(s, 0, this.isOppositeEndianness_);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadDouble(out double value) {
    if (!this.TryConsumeSpan(8, out var s)) {
      value = 0;
      return false;
    }
    value = ReadDouble(s, 0, this.isOppositeEndianness_);
    return true;
  }

  public bool TryReadBool(IntegerType integerType, out bool value) {
    switch (integerType) {
      case IntegerType.Byte:
        if (!this.TryReadByte(out var b)) { value = false; return false; }
        value = b != 0; return true;
      case IntegerType.SByte:
        if (!this.TryReadSByte(out var sb)) { value = false; return false; }
        value = sb != 0; return true;
      case IntegerType.Int16:
        if (!this.TryReadInt16(out var i16)) { value = false; return false; }
        value = i16 != 0; return true;
      case IntegerType.UInt16:
        if (!this.TryReadUInt16(out var u16)) { value = false; return false; }
        value = u16 != 0; return true;
      case IntegerType.Int32:
        if (!this.TryReadInt32(out var i32)) { value = false; return false; }
        value = i32 != 0; return true;
      case IntegerType.UInt32:
        if (!this.TryReadUInt32(out var u32)) { value = false; return false; }
        value = u32 != 0; return true;
      case IntegerType.Int64:
        if (!this.TryReadInt64(out var i64)) { value = false; return false; }
        value = i64 != 0; return true;
      case IntegerType.UInt64:
        if (!this.TryReadUInt64(out var u64)) { value = false; return false; }
        value = u64 != 0; return true;
      default:
        value = false;
        return false;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  internal static void ReverseSpanElements(Span<byte> bytes, int stride) {
    if (stride == 2) {
      var shorts = MemoryMarshal.Cast<byte, short>(bytes);
      BinaryPrimitives.ReverseEndianness(shorts, shorts);
      return;
    }
    if (stride == 4) {
      var ints = MemoryMarshal.Cast<byte, int>(bytes);
      BinaryPrimitives.ReverseEndianness(ints, ints);
      return;
    }
    if (stride == 8) {
      var longs = MemoryMarshal.Cast<byte, long>(bytes);
      BinaryPrimitives.ReverseEndianness(longs, longs);
      return;
    }
    for (var i = 0; i < bytes.Length; i += stride) {
      bytes.Slice(i, stride).Reverse();
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static void CopyAndMaybeReverse_(
      ReadOnlySpan<byte> src,
      Span<byte> dst,
      int stride,
      bool reverse) {
    if (!reverse || stride <= 1) {
      src.CopyTo(dst);
      return;
    }

    if (stride == 2) {
      BinaryPrimitives.ReverseEndianness(
          MemoryMarshal.Cast<byte, short>(src),
          MemoryMarshal.Cast<byte, short>(dst));
      return;
    }

    if (stride == 4) {
      BinaryPrimitives.ReverseEndianness(
          MemoryMarshal.Cast<byte, int>(src),
          MemoryMarshal.Cast<byte, int>(dst));
      return;
    }

    if (stride == 8) {
      BinaryPrimitives.ReverseEndianness(
          MemoryMarshal.Cast<byte, long>(src),
          MemoryMarshal.Cast<byte, long>(dst));
      return;
    }

    src.CopyTo(dst);
    ReverseSpanElements(dst, stride);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadPrimitives<T>(scoped Span<T> dst) where T : unmanaged
    => this.TryReadPrimitives(dst, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadPrimitives<T>(scoped Span<T> dst, bool reverse)
      where T : unmanaged {
    if (dst.IsEmpty) {
      return true;
    }

    var bytes = MemoryMarshal.AsBytes(dst);
    if (!this.TryConsumeSpan(bytes.Length, out var src)) {
      return false;
    }

    CopyAndMaybeReverse_(src, bytes, Unsafe.SizeOf<T>(), reverse);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadUnmanagedStructs<T>(scoped Span<T> dst, int componentStride)
      where T : unmanaged
    => this.TryReadUnmanagedStructs(dst, componentStride, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadUnmanagedStructs<T>(
      scoped Span<T> dst,
      int componentStride,
      bool reverse)
      where T : unmanaged {
    if (dst.IsEmpty) {
      return true;
    }

    var bytes = MemoryMarshal.AsBytes(dst);
    if (!this.TryConsumeSpan(bytes.Length, out var src)) {
      return false;
    }

    CopyAndMaybeReverse_(src, bytes, componentStride, reverse);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadFixedEndianUnmanagedStructs<T>(
      scoped Span<T> dst,
      int componentStride,
      Endianness fixedEndianness)
      where T : unmanaged {
    if (dst.IsEmpty) {
      return true;
    }

    var bytes = MemoryMarshal.AsBytes(dst);
    if (!this.TryConsumeSpan(bytes.Length, out var src)) {
      return false;
    }

    var hostEndian = BitConverter.IsLittleEndian
        ? Endianness.LittleEndian
        : Endianness.BigEndian;
    CopyAndMaybeReverse_(src, bytes, componentStride, fixedEndianness != hostEndian);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadKnownFloatStruct<T>(out T value) where T : unmanaged
    => this.TryReadKnownFloatStruct(out value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadKnownFloatStruct<T>(out T value, bool reverse)
      where T : unmanaged {
    var byteLen = Unsafe.SizeOf<T>();
    if (!this.TryConsumeSpan(byteLen, out var src)) {
      value = default;
      return false;
    }

    value = Unsafe.ReadUnaligned<T>(ref MemoryMarshal.GetReference(src));
    if (reverse) {
      ReverseSpanElements(
          MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref value, 1)),
          sizeof(float));
    }
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadVector2(out Vector2 value) => this.TryReadKnownFloatStruct(out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadVector2(out Vector2 value, bool reverse)
    => this.TryReadKnownFloatStruct(out value, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadVector3(out Vector3 value) => this.TryReadKnownFloatStruct(out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadVector3(out Vector3 value, bool reverse)
    => this.TryReadKnownFloatStruct(out value, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadVector4(out Vector4 value) => this.TryReadKnownFloatStruct(out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadVector4(out Vector4 value, bool reverse)
    => this.TryReadKnownFloatStruct(out value, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadMatrix3x2(out Matrix3x2 value) => this.TryReadKnownFloatStruct(out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadMatrix3x2(out Matrix3x2 value, bool reverse)
    => this.TryReadKnownFloatStruct(out value, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadMatrix4x4(out Matrix4x4 value) => this.TryReadKnownFloatStruct(out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadMatrix4x4(out Matrix4x4 value, bool reverse)
    => this.TryReadKnownFloatStruct(out value, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadQuaternion(out Quaternion value) => this.TryReadKnownFloatStruct(out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryReadQuaternion(out Quaternion value, bool reverse)
    => this.TryReadKnownFloatStruct(out value, reverse);

  public bool TryReadGuid(out Guid value) {
    if (!this.TryConsumeSpan(16, out var src)) {
      value = default;
      return false;
    }

    value = new Guid(src, bigEndian: this.endianness_ == Endianness.BigEndian);
    return true;
  }

  public bool TryReadStringWithExactByteCount(
      int byteCount,
      TextEncoding encodingType,
      char padChar,
      bool trimPadding,
      out string value) {
    if (byteCount == 0) {
      value = string.Empty;
      return true;
    }

    if (!this.TryConsumeSpan(byteCount, out var src)) {
      value = string.Empty;
      return false;
    }

    if (trimPadding) {
      var nullIdx = src.IndexOf((byte) 0);
      if (nullIdx >= 0) {
        src = src.Slice(0, nullIdx);
      }
      if (padChar != '\0' && padChar < 0x80) {
        src = src.TrimEnd((byte) padChar);
      }
    }

    var encoding = encodingType switch {
        TextEncoding.Utf8   => Encoding.UTF8,
        TextEncoding.Latin1 => Encoding.Latin1,
        _                   => Encoding.ASCII,
    };
    value = src.Length == 0 ? string.Empty : encoding.GetString(src);
    return true;
  }

  public bool TryReadNullTerminatedString(
      TextEncoding encodingType,
      out string value) {
    var rem = this.span_.Slice(this.pos_);
    var nullIdx = rem.IndexOf((byte) 0);
    if (nullIdx < 0) {
      value = string.Empty;
      return false;
    }

    var raw = rem.Slice(0, nullIdx);
    this.pos_ += nullIdx + 1;
    value = raw.Length == 0
        ? string.Empty
        : encodingType switch {
            TextEncoding.Utf8   => Encoding.UTF8.GetString(raw),
            TextEncoding.Latin1 => Encoding.Latin1.GetString(raw),
            _                   => Encoding.ASCII.GetString(raw),
        };
    return true;
  }
}
#endif

