#if NET8_0_OR_GREATER
using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Unicode;

namespace schema.binary;

public sealed class SpanDestinationTooSmallException(string message)
    : InvalidOperationException(message);

public ref struct SchemaSpanWriter {
  private Span<byte> span_;
  private int pos_;
  private int committedBytes_;
  private readonly long basePosition_;
  private IBufferWriter<byte>? bufferWriter_;
  private Endianness endianness_;
  private bool isOppositeEndianness_;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public SchemaSpanWriter(
      Span<byte> destination,
      Endianness? endianness = null,
      long basePosition = 0) {
    this.span_ = destination;
    this.pos_ = 0;
    this.committedBytes_ = 0;
    this.basePosition_ = basePosition;
    this.bufferWriter_ = null;
    var hostEndian = BitConverter.IsLittleEndian
        ? Endianness.LittleEndian
        : Endianness.BigEndian;
    this.endianness_ = endianness ?? hostEndian;
    this.isOppositeEndianness_ = this.endianness_ != hostEndian;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public SchemaSpanWriter(
      Span<byte> destination,
      Endianness endianness,
      bool isOppositeEndianness,
      long basePosition = 0) {
    this.span_ = destination;
    this.pos_ = 0;
    this.committedBytes_ = 0;
    this.basePosition_ = basePosition;
    this.bufferWriter_ = null;
    this.endianness_ = endianness;
    this.isOppositeEndianness_ = isOppositeEndianness;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public SchemaSpanWriter(
      IBufferWriter<byte> destination,
      Endianness? endianness = null,
      int initialSizeHint = 256,
      long basePosition = 0) {
    this.bufferWriter_ = destination ?? throw new ArgumentNullException(nameof(destination));
    this.span_ = destination.GetSpan(initialSizeHint);
    this.pos_ = 0;
    this.committedBytes_ = 0;
    this.basePosition_ = basePosition;
    var hostEndian = BitConverter.IsLittleEndian
        ? Endianness.LittleEndian
        : Endianness.BigEndian;
    this.endianness_ = endianness ?? hostEndian;
    this.isOppositeEndianness_ = this.endianness_ != hostEndian;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public SchemaSpanWriter(
      IBufferWriter<byte> destination,
      Endianness endianness,
      bool isOppositeEndianness,
      int initialSizeHint,
      long basePosition = 0) {
    this.bufferWriter_ = destination ?? throw new ArgumentNullException(nameof(destination));
    this.span_ = destination.GetSpan(initialSizeHint);
    this.pos_ = 0;
    this.committedBytes_ = 0;
    this.basePosition_ = basePosition;
    this.endianness_ = endianness;
    this.isOppositeEndianness_ = isOppositeEndianness;
  }

  public readonly int BytesWritten {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.committedBytes_ + this.pos_;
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
  public void Align(uint amt, byte fillByte = 0) {
    if (amt == 0) {
      ThrowAlignZero_();
    }
    if (amt == 1) {
      return;
    }

    var pos = this.basePosition_ + this.BytesWritten;
    var delta = AlignUtil.GetAlignmentDelta(pos, amt);

    if (delta == 0) {
      return;
    }

    var dst = this.AllocateSpan(checked((int) delta));
    if (fillByte == 0) {
      dst.Clear();
    } else {
      dst.Fill(fillByte);
    }
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private static void ThrowAlignZero_()
    => throw new ArgumentOutOfRangeException("amt", "Alignment must be positive.");

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteBools(scoped ReadOnlySpan<bool> src) {
    if (src.IsEmpty) {
      return;
    }

    var dst = this.AllocateSpan(src.Length);
    for (var i = 0; i < src.Length; ++i) {
      dst[i] = (byte) (src[i] ? 1 : 0);
    }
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
  public Span<byte> AllocateSpan(int byteCount) {
    ArgumentOutOfRangeException.ThrowIfNegative(byteCount);
    var pos = this.pos_;
    if ((uint) byteCount <= (uint) (this.span_.Length - pos)) {
      var slice = MemoryMarshal.CreateSpan(
          ref Unsafe.Add(ref MemoryMarshal.GetReference(this.span_), pos),
          byteCount);
      this.pos_ = pos + byteCount;
      return slice;
    }

    return this.GrowAndAllocateSpan_(byteCount);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private Span<byte> GrowAndAllocateSpan_(int byteCount) {
    var writer = this.bufferWriter_;
    if (writer == null) {
      throw new SpanDestinationTooSmallException(
          $"Destination span exhausted while trying to write {byteCount} byte(s).");
    }

    if (this.pos_ > 0) {
      writer.Advance(this.pos_);
      this.committedBytes_ += this.pos_;
      this.pos_ = 0;
    }

    var hint = Math.Max(byteCount, 256);
    this.span_ = writer.GetSpan(hint);
    if (this.span_.Length < byteCount) {
      throw new InvalidOperationException(
          $"IBufferWriter<byte>.GetSpan({hint}) returned only {this.span_.Length} bytes.");
    }

    var slice = MemoryMarshal.CreateSpan(
        ref MemoryMarshal.GetReference(this.span_),
        byteCount);
    this.pos_ = byteCount;
    return slice;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Flush() {
    var writer = this.bufferWriter_;
    if (writer != null && this.pos_ > 0) {
      writer.Advance(this.pos_);
      this.committedBytes_ += this.pos_;
      this.pos_ = 0;
      this.span_ = default;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteByte(Span<byte> d, int offset, byte value)
    => Unsafe.Add(ref MemoryMarshal.GetReference(d), offset) = value;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteSByte(Span<byte> d, int offset, sbyte value)
    => Unsafe.Add(ref MemoryMarshal.GetReference(d), offset) = unchecked((byte) value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteInt16(Span<byte> d, int offset, short value, bool reverse) {
    var v = reverse ? BinaryPrimitives.ReverseEndianness(value) : value;
    Unsafe.WriteUnaligned(ref Unsafe.Add(ref MemoryMarshal.GetReference(d), offset), v);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteUInt16(Span<byte> d, int offset, ushort value, bool reverse) {
    var v = reverse ? BinaryPrimitives.ReverseEndianness(value) : value;
    Unsafe.WriteUnaligned(ref Unsafe.Add(ref MemoryMarshal.GetReference(d), offset), v);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteUInt24(Span<byte> d, int offset, uint value, bool reverse) {
    ref var r = ref Unsafe.Add(ref MemoryMarshal.GetReference(d), offset);
    var isLittleWire = BitConverter.IsLittleEndian ^ reverse;
    if (isLittleWire) {
      r = (byte) value;
      Unsafe.Add(ref r, 1) = (byte) (value >> 8);
      Unsafe.Add(ref r, 2) = (byte) (value >> 16);
    } else {
      r = (byte) (value >> 16);
      Unsafe.Add(ref r, 1) = (byte) (value >> 8);
      Unsafe.Add(ref r, 2) = (byte) value;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteInt32(Span<byte> d, int offset, int value, bool reverse) {
    var v = reverse ? BinaryPrimitives.ReverseEndianness(value) : value;
    Unsafe.WriteUnaligned(ref Unsafe.Add(ref MemoryMarshal.GetReference(d), offset), v);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteUInt32(Span<byte> d, int offset, uint value, bool reverse) {
    var v = reverse ? BinaryPrimitives.ReverseEndianness(value) : value;
    Unsafe.WriteUnaligned(ref Unsafe.Add(ref MemoryMarshal.GetReference(d), offset), v);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteInt64(Span<byte> d, int offset, long value, bool reverse) {
    var v = reverse ? BinaryPrimitives.ReverseEndianness(value) : value;
    Unsafe.WriteUnaligned(ref Unsafe.Add(ref MemoryMarshal.GetReference(d), offset), v);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteUInt64(Span<byte> d, int offset, ulong value, bool reverse) {
    var v = reverse ? BinaryPrimitives.ReverseEndianness(value) : value;
    Unsafe.WriteUnaligned(ref Unsafe.Add(ref MemoryMarshal.GetReference(d), offset), v);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteSingle(Span<byte> d, int offset, float value, bool reverse) {
    var raw = BitConverter.SingleToUInt32Bits(value);
    if (reverse) {
      raw = BinaryPrimitives.ReverseEndianness(raw);
    }
    Unsafe.WriteUnaligned(ref Unsafe.Add(ref MemoryMarshal.GetReference(d), offset), raw);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void WriteDouble(Span<byte> d, int offset, double value, bool reverse) {
    var raw = BitConverter.DoubleToUInt64Bits(value);
    if (reverse) {
      raw = BinaryPrimitives.ReverseEndianness(raw);
    }
    Unsafe.WriteUnaligned(ref Unsafe.Add(ref MemoryMarshal.GetReference(d), offset), raw);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteByte(byte value) => this.AllocateSpan(1)[0] = value;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSByte(sbyte value) => this.AllocateSpan(1)[0] = unchecked((byte) value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt16(short value)
    => WriteInt16(this.AllocateSpan(2), 0, value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt16(ushort value)
    => WriteUInt16(this.AllocateSpan(2), 0, value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt24(uint value)
    => WriteUInt24(this.AllocateSpan(3), 0, value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt32(int value)
    => WriteInt32(this.AllocateSpan(4), 0, value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt32(uint value)
    => WriteUInt32(this.AllocateSpan(4), 0, value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt64(long value)
    => WriteInt64(this.AllocateSpan(8), 0, value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt64(ulong value)
    => WriteUInt64(this.AllocateSpan(8), 0, value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSingle(float value)
    => WriteSingle(this.AllocateSpan(4), 0, value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteDouble(double value)
    => WriteDouble(this.AllocateSpan(8), 0, value, this.isOppositeEndianness_);

  public void WriteBool(IntegerType integerType, bool value) {
    var b = value ? 1 : 0;
    switch (integerType) {
      case IntegerType.Byte:   this.WriteByte((byte) b); break;
      case IntegerType.SByte:  this.WriteSByte((sbyte) b); break;
      case IntegerType.Int16:  this.WriteInt16((short) b); break;
      case IntegerType.UInt16: this.WriteUInt16((ushort) b); break;
      case IntegerType.Int32:  this.WriteInt32(b); break;
      case IntegerType.UInt32: this.WriteUInt32((uint) b); break;
      case IntegerType.Int64:  this.WriteInt64(b); break;
      case IntegerType.UInt64: this.WriteUInt64((ulong) b); break;
      default:
        throw new ArgumentOutOfRangeException(nameof(integerType), integerType, null);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteBytes(ReadOnlySpan<byte> bytes) {
    if (bytes.IsEmpty) {
      return;
    }

    if ((uint) bytes.Length <= (uint) (this.span_.Length - this.pos_)) {
      bytes.CopyTo(this.AllocateSpan(bytes.Length));
      return;
    }

    this.WriteBytesSlow_(bytes);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void WriteBytesSlow_(ReadOnlySpan<byte> bytes) {
    if (this.bufferWriter_ == null) {
      throw new SpanDestinationTooSmallException(
          $"Destination span exhausted while writing {bytes.Length} byte(s).");
    }

    var offset = 0;
    while (offset < bytes.Length) {
      var avail = this.span_.Length - this.pos_;
      if (avail <= 0) {
        this.bufferWriter_.Advance(this.pos_);
        this.committedBytes_ += this.pos_;
        this.pos_ = 0;
        var hint = Math.Max(bytes.Length - offset, 256);
        this.span_ = this.bufferWriter_.GetSpan(hint);
        avail = this.span_.Length;
        if (avail <= 0) {
          throw new InvalidOperationException(
              $"IBufferWriter<byte>.GetSpan({hint}) returned an empty span.");
        }
      }

      var chunk = Math.Min(bytes.Length - offset, avail);
      bytes.Slice(offset, chunk).CopyTo(this.span_.Slice(this.pos_, chunk));
      this.pos_ += chunk;
      offset += chunk;
    }
  }

  public void WriteRepeated(byte fillByte, int count) {
    if (count <= 0) {
      return;
    }

    var remaining = count;
    while (remaining > 0) {
      var avail = this.span_.Length - this.pos_;
      if (avail <= 0) {
        if (this.bufferWriter_ == null) {
          throw new SpanDestinationTooSmallException("Destination span exhausted.");
        }
        this.bufferWriter_.Advance(this.pos_);
        this.committedBytes_ += this.pos_;
        this.pos_ = 0;
        var hint = Math.Max(remaining, 256);
        this.span_ = this.bufferWriter_.GetSpan(hint);
        avail = this.span_.Length;
        if (avail <= 0) {
          throw new InvalidOperationException(
              $"IBufferWriter<byte>.GetSpan({hint}) returned an empty span.");
        }
      }

      var chunk = Math.Min(remaining, avail);
      this.span_.Slice(this.pos_, chunk).Fill(fillByte);
      this.pos_ += chunk;
      remaining -= chunk;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePrimitives<T>(ReadOnlySpan<T> values) where T : unmanaged
    => this.WriteUnmanagedStructs(values, Unsafe.SizeOf<T>(), this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WritePrimitives<T>(ReadOnlySpan<T> values, bool reverse)
      where T : unmanaged
    => this.WriteUnmanagedStructs(values, Unsafe.SizeOf<T>(), reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUnmanagedStructs<T>(ReadOnlySpan<T> values, int componentStride)
      where T : unmanaged
    => this.WriteUnmanagedStructs(values, componentStride, this.isOppositeEndianness_);

  public void WriteUnmanagedStructs<T>(
      ReadOnlySpan<T> values,
      int componentStride,
      bool reverse)
      where T : unmanaged {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(componentStride);
    if (values.IsEmpty) {
      return;
    }

    var src = MemoryMarshal.AsBytes(values);
    if (componentStride <= 1 || !reverse) {
      this.WriteBytes(src);
      return;
    }

    this.WriteBytesAndFlipCore_(src, componentStride);
  }

  public void WriteFixedEndianUnmanagedStructs<T>(
      ReadOnlySpan<T> values,
      int componentStride,
      Endianness fixedEndianness)
      where T : unmanaged {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(componentStride);
    if (values.IsEmpty) {
      return;
    }

    var src = MemoryMarshal.AsBytes(values);
    var hostEndian = BitConverter.IsLittleEndian
        ? Endianness.LittleEndian
        : Endianness.BigEndian;
    if (componentStride <= 1 || fixedEndianness == hostEndian) {
      this.WriteBytes(src);
      return;
    }

    this.WriteBytesAndFlipCore_(src, componentStride);
  }

  private void WriteBytesAndFlipCore_(ReadOnlySpan<byte> src, int stride) {
    var offset = 0;
    while (offset < src.Length) {
      var remaining = src.Length - offset;
      var avail = this.span_.Length - this.pos_;
      if (avail < stride) {
        if (this.bufferWriter_ == null) {
          throw new SpanDestinationTooSmallException("Destination span exhausted.");
        }
        this.bufferWriter_.Advance(this.pos_);
        this.committedBytes_ += this.pos_;
        this.pos_ = 0;
        var hint = Math.Max(remaining, Math.Max(256, stride));
        this.span_ = this.bufferWriter_.GetSpan(hint);
        avail = this.span_.Length;
        if (avail < stride) {
          throw new InvalidOperationException(
              $"IBufferWriter<byte>.GetSpan({hint}) returned only {avail} byte(s), fewer than stride {stride}.");
        }
      }

      var chunk = Math.Min(remaining, (avail / stride) * stride);
      var dst = this.AllocateSpan(chunk);
      src.Slice(offset, chunk).CopyTo(dst);
      SchemaSpanReader.ReverseSpanElements(dst, stride);
      offset += chunk;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteKnownFloatStruct<T>(in T value) where T : unmanaged
    => this.WriteKnownFloatStruct(in value, this.isOppositeEndianness_);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteKnownFloatStruct<T>(in T value, bool reverse)
      where T : unmanaged {
    var len = Unsafe.SizeOf<T>();
    var dst = this.AllocateSpan(len);
    MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in value, 1)).CopyTo(dst);
    if (reverse) {
      SchemaSpanReader.ReverseSpanElements(dst, sizeof(float));
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteVector2(in Vector2 v) => this.WriteKnownFloatStruct(in v);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteVector2(in Vector2 v, bool reverse) => this.WriteKnownFloatStruct(in v, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteVector3(in Vector3 v) => this.WriteKnownFloatStruct(in v);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteVector3(in Vector3 v, bool reverse) => this.WriteKnownFloatStruct(in v, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteVector4(in Vector4 v) => this.WriteKnownFloatStruct(in v);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteVector4(in Vector4 v, bool reverse) => this.WriteKnownFloatStruct(in v, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteMatrix3x2(in Matrix3x2 v) => this.WriteKnownFloatStruct(in v);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteMatrix3x2(in Matrix3x2 v, bool reverse) => this.WriteKnownFloatStruct(in v, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteMatrix4x4(in Matrix4x4 v) => this.WriteKnownFloatStruct(in v);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteMatrix4x4(in Matrix4x4 v, bool reverse) => this.WriteKnownFloatStruct(in v, reverse);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteQuaternion(in Quaternion v) => this.WriteKnownFloatStruct(in v);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteQuaternion(in Quaternion v, bool reverse) => this.WriteKnownFloatStruct(in v, reverse);

  public void WriteGuid(in Guid v) {
    var dst = this.AllocateSpan(16);
    v.TryWriteBytes(dst, bigEndian: this.endianness_ == Endianness.BigEndian, out _);
  }

  public void WriteNullTerminatedString(string? value, TextEncoding encodingType) {
    var nulByteLen = encodingType switch {
        TextEncoding.Utf16 => 2,
        TextEncoding.Utf32 => 4,
        _                  => 1,
    };
    var encoding = SchemaSpanReader.GetEncoding(encodingType, this.endianness_);
    if (string.IsNullOrEmpty(value)) {
      this.AllocateSpan(nulByteLen).Clear();
      return;
    }

    var byteCount = encoding.GetByteCount(value);
    var dst = this.AllocateSpan(byteCount + nulByteLen);
    encoding.GetBytes(value.AsSpan(), dst);
    dst.Slice(byteCount, nulByteLen).Clear();
  }

  public void WriteStringWithExactByteCount(
      string? value,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        value.AsSpan(),
        byteCount,
        TextEncoding.Ascii,
        padChar);

  public void WriteStringWithExactByteCount(
      ReadOnlySpan<char> value,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        value,
        byteCount,
        TextEncoding.Ascii,
        padChar);

  public void WriteStringWithExactByteCount(
      TextEncoding encodingType,
      string? value,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        value.AsSpan(),
        byteCount,
        encodingType,
        padChar);

  public void WriteStringWithExactByteCount(
      TextEncoding encodingType,
      ReadOnlySpan<char> value,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        value,
        byteCount,
        encodingType,
        padChar);

  public void WriteStringWithExactByteCount(
      string? value,
      int byteCount,
      TextEncoding encodingType,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(
        value.AsSpan(),
        byteCount,
        encodingType,
        padChar);

  public void WriteStringWithExactByteCount(
      ReadOnlySpan<char> value,
      int byteCount,
      TextEncoding encodingType,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount_(
        value,
        byteCount,
        SchemaSpanReader.GetEncoding(encodingType, this.endianness_),
        encodingType == TextEncoding.Utf8,
        encodingType is TextEncoding.Ascii or TextEncoding.Latin1 or TextEncoding.Windows1252,
        padChar);

  public void WriteStringWithExactByteCount(
      Encoding encoding,
      string? value,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount(encoding, value.AsSpan(), byteCount, padChar);

  public void WriteStringWithExactByteCount(
      Encoding encoding,
      ReadOnlySpan<char> value,
      int byteCount,
      char padChar = '\0')
    => this.WriteStringWithExactByteCount_(
        value,
        byteCount,
        encoding,
        encoding.CodePage == 65001,
        encoding.IsSingleByte,
        padChar);

  private void WriteStringWithExactByteCount_(
      ReadOnlySpan<char> src,
      int byteCount,
      Encoding encoding,
      bool isUtf8,
      bool isSingleByte,
      char padChar) {
    ArgumentOutOfRangeException.ThrowIfNegative(byteCount);
    if (byteCount == 0) {
      return;
    }

    var dst = this.AllocateSpan(byteCount);
    var written = 0;
    if (!src.IsEmpty) {
      var actualByteCount = encoding.GetByteCount(src);
      if (actualByteCount <= byteCount) {
        written = encoding.GetBytes(src, dst);
      } else if (isUtf8) {
        Utf8.FromUtf16(src, dst, out _, out written, replaceInvalidSequences: true);
      } else if (isSingleByte) {
        written = encoding.GetBytes(src.Slice(0, byteCount), dst);
      } else {
        encoding.GetEncoder().Convert(src, dst, flush: true, out _, out written, out _);
      }
    }

    if (written < byteCount) {
      var tail = dst.Slice(written);
      if (padChar == '\0') {
        tail.Clear();
      } else {
        Span<char> padCharBuf = [padChar];
        Span<byte> padUnitBuf = stackalloc byte[8];
        var padUnitLen = encoding.GetBytes(padCharBuf, padUnitBuf);
        var padUnit = padUnitBuf.Slice(0, padUnitLen);
        if (padUnitLen == 1) {
          tail.Fill(padUnit[0]);
        } else {
          var offset = 0;
          while (offset + padUnitLen <= tail.Length) {
            padUnit.CopyTo(tail.Slice(offset));
            offset += padUnitLen;
          }
          if (offset < tail.Length) {
            tail.Slice(offset).Clear();
          }
        }
      }
    }
  }
}
#endif

