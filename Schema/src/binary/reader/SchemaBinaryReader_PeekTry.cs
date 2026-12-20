using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private bool HasRemainingBytes_(long byteCount) {
    if (byteCount <= 0) {
      return true;
    }

    if (this.windowAvailableEnd_ - this.windowPos_ >= byteCount) {
      return true;
    }

    if (this.IsUnboundedNonSeekableScope_) {
      return byteCount <= int.MaxValue &&
             this.EnsureBufferedForPeek_((int) byteCount);
    }

    return this.RemainingInCurrentScopeOrMax_ >= byteCount;
  }

  public bool TryReadByte(out byte value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) {
      value = default;
      return false;
    }
    value = this.ReadByte();
    return true;
  }

  public bool TryReadSByte(out sbyte value) {
    if (!this.HasRemainingBytes_(sizeof(sbyte))) {
      value = default;
      return false;
    }
    value = this.ReadSByte();
    return true;
  }

  public bool TryReadInt16(out short value) {
    if (!this.HasRemainingBytes_(sizeof(short))) {
      value = default;
      return false;
    }
    value = this.ReadInt16();
    return true;
  }

  public bool TryReadUInt16(out ushort value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) {
      value = default;
      return false;
    }
    value = this.ReadUInt16();
    return true;
  }

  public bool TryReadInt24(out int value) {
    if (!this.HasRemainingBytes_(3)) {
      value = default;
      return false;
    }
    value = this.ReadInt24();
    return true;
  }

  public bool TryReadUInt24(out uint value) {
    if (!this.HasRemainingBytes_(3)) {
      value = default;
      return false;
    }
    value = this.ReadUInt24();
    return true;
  }

  public bool TryReadInt32(out int value) {
    if (!this.HasRemainingBytes_(sizeof(int))) {
      value = default;
      return false;
    }
    value = this.ReadInt32();
    return true;
  }

  public bool TryReadUInt32(out uint value) {
    if (!this.HasRemainingBytes_(sizeof(uint))) {
      value = default;
      return false;
    }
    value = this.ReadUInt32();
    return true;
  }

  public bool TryReadInt64(out long value) {
    if (!this.HasRemainingBytes_(sizeof(long))) {
      value = default;
      return false;
    }
    value = this.ReadInt64();
    return true;
  }

  public bool TryReadUInt64(out ulong value) {
    if (!this.HasRemainingBytes_(sizeof(ulong))) {
      value = default;
      return false;
    }
    value = this.ReadUInt64();
    return true;
  }

  public bool TryReadHalf(out float value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) {
      value = default;
      return false;
    }
    value = this.ReadHalf();
    return true;
  }

  public bool TryReadSingle(out float value) {
    if (!this.HasRemainingBytes_(sizeof(float))) {
      value = default;
      return false;
    }
    value = this.ReadSingle();
    return true;
  }

  public bool TryReadDouble(out double value) {
    if (!this.HasRemainingBytes_(sizeof(double))) {
      value = default;
      return false;
    }
    value = this.ReadDouble();
    return true;
  }

  public bool TryReadBytes(Span<byte> dst) {
    if (!this.HasRemainingBytes_(dst.Length)) {
      return false;
    }

    this.ReadBytes(dst);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private T PeekScalar_<T>(int size) where T : unmanaged {
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= size) {
#if NET8_0_OR_GREATER
      return Unsafe.ReadUnaligned<T>(
          ref Unsafe.Add(
              ref MemoryMarshal.GetArrayDataReference(this.windowArray_),
              pos));
#else
      return Unsafe.ReadUnaligned<T>(ref this.windowArray_[pos]);
#endif
    }

    return this.PeekScalarSlow_<T>(size);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private T PeekScalarSlow_<T>(int size) where T : unmanaged {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var remaining = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (size > remaining) {
        this.ThrowInsufficientBytes_(size, remaining);
      }

      return Unsafe.ReadUnaligned<T>(
          ref MemoryMarshal.GetReference(
              this.directMemory_.Span.Slice(pos, size)));
    }

    if (!this.EnsureBufferedForPeek_(size)) {
      this.AssertCanReadBytes_(size);
      throw new System.IO.EndOfStreamException();
    }

    return Unsafe.ReadUnaligned<T>(ref this.windowArray_[this.windowPos_]);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private bool TryPeekScalar_<T>(int size, out T value) where T : unmanaged {
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= size) {
#if NET8_0_OR_GREATER
      value = Unsafe.ReadUnaligned<T>(
          ref Unsafe.Add(
              ref MemoryMarshal.GetArrayDataReference(this.windowArray_),
              pos));
#else
      value = Unsafe.ReadUnaligned<T>(ref this.windowArray_[pos]);
#endif
      return true;
    }

    return this.TryPeekScalarSlow_<T>(size, out value);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private bool TryPeekScalarSlow_<T>(int size, out T value) where T : unmanaged {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var remaining = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (size > remaining) {
        value = default;
        return false;
      }

      value = Unsafe.ReadUnaligned<T>(
          ref MemoryMarshal.GetReference(
              this.directMemory_.Span.Slice(pos, size)));
      return true;
    }

    if (!this.EnsureBufferedForPeek_(size)) {
      value = default;
      return false;
    }

    value = Unsafe.ReadUnaligned<T>(ref this.windowArray_[this.windowPos_]);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public byte PeekByte() => this.PeekScalar_<byte>(sizeof(byte));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public sbyte PeekSByte() => this.PeekScalar_<sbyte>(sizeof(sbyte));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public short PeekInt16() {
    var val = this.PeekScalar_<short>(sizeof(short));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ushort PeekUInt16() {
    var val = this.PeekScalar_<ushort>(sizeof(ushort));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int PeekInt24() {
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= 3) {
      return ConvertInt24_(
          new ReadOnlySpan<byte>(this.windowArray_, pos, 3),
          0,
          isBigEndian);
    }

    return this.PeekInt24Slow_(isBigEndian);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private int PeekInt24Slow_(bool isBigEndian) {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var remaining = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (remaining < 3) {
        this.ThrowInsufficientBytes_(3, remaining);
      }

      return ConvertInt24_(this.directMemory_.Span.Slice(pos, 3), 0, isBigEndian);
    }

    if (!this.EnsureBufferedForPeek_(3)) {
      this.AssertCanReadBytes_(3);
      throw new System.IO.EndOfStreamException();
    }

    return ConvertInt24_(
        new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, 3),
        0,
        isBigEndian);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint PeekUInt24() {
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= 3) {
      return ConvertUInt24_(
          new ReadOnlySpan<byte>(this.windowArray_, pos, 3),
          0,
          isBigEndian);
    }

    return this.PeekUInt24Slow_(isBigEndian);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private uint PeekUInt24Slow_(bool isBigEndian) {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var remaining = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (remaining < 3) {
        this.ThrowInsufficientBytes_(3, remaining);
      }

      return ConvertUInt24_(this.directMemory_.Span.Slice(pos, 3), 0, isBigEndian);
    }

    if (!this.EnsureBufferedForPeek_(3)) {
      this.AssertCanReadBytes_(3);
      throw new System.IO.EndOfStreamException();
    }

    return ConvertUInt24_(
        new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, 3),
        0,
        isBigEndian);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int PeekInt32() {
    var val = this.PeekScalar_<int>(sizeof(int));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint PeekUInt32() {
    var val = this.PeekScalar_<uint>(sizeof(uint));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long PeekInt64() {
    var val = this.PeekScalar_<long>(sizeof(long));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ulong PeekUInt64() {
    var val = this.PeekScalar_<ulong>(sizeof(ulong));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float PeekHalf() => ConvertHalf_(this.PeekUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float PeekSingle() {
    var bits = this.PeekScalar_<int>(sizeof(int));
    if (this.isOppositeEndianness_) {
      bits = BinaryPrimitives.ReverseEndianness(bits);
    }
#if NET6_0_OR_GREATER
    return BitConverter.Int32BitsToSingle(bits);
#else
    return Unsafe.As<int, float>(ref bits);
#endif
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public double PeekDouble() {
    var bits = this.PeekScalar_<long>(sizeof(long));
    if (this.isOppositeEndianness_) {
      bits = BinaryPrimitives.ReverseEndianness(bits);
    }
#if NET6_0_OR_GREATER
    return BitConverter.Int64BitsToDouble(bits);
#else
    return Unsafe.As<long, double>(ref bits);
#endif
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PeekBytes(Span<byte> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= dst.Length) {
      new ReadOnlySpan<byte>(this.windowArray_, pos, dst.Length).CopyTo(dst);
      return;
    }

    this.PeekBytesSlow_(dst);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private void PeekBytesSlow_(Span<byte> dst) {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var remaining = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (dst.Length > remaining) {
        this.ThrowInsufficientBytes_(dst.Length, remaining);
      }

      this.directMemory_.Span.Slice(pos, dst.Length).CopyTo(dst);
      return;
    }

    if (dst.Length <= READ_AHEAD_BUFFER_SIZE_ &&
        this.EnsureBufferedForPeek_(dst.Length)) {
      new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, dst.Length)
          .CopyTo(dst);
      return;
    }

    var posBefore = this.Position;
    try {
      this.ReadBytes(dst);
    } finally {
      this.Position = posBefore;
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekByte(out byte value)
    => this.TryPeekScalar_(sizeof(byte), out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekSByte(out sbyte value)
    => this.TryPeekScalar_(sizeof(sbyte), out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekInt16(out short value) {
    if (!this.TryPeekScalar_<short>(sizeof(short), out var raw)) {
      value = default;
      return false;
    }
    value = this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(raw)
        : raw;
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekUInt16(out ushort value) {
    if (!this.TryPeekScalar_<ushort>(sizeof(ushort), out var raw)) {
      value = default;
      return false;
    }
    value = this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(raw)
        : raw;
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekInt24(out int value) {
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= 3) {
      value = ConvertInt24_(
          new ReadOnlySpan<byte>(this.windowArray_, pos, 3),
          0,
          isBigEndian);
      return true;
    }
    return this.TryPeekInt24Slow_(isBigEndian, out value);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private bool TryPeekInt24Slow_(bool isBigEndian, out int value) {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var remaining = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (remaining < 3) {
        value = default;
        return false;
      }
      value = ConvertInt24_(this.directMemory_.Span.Slice(pos, 3), 0, isBigEndian);
      return true;
    }
    if (!this.EnsureBufferedForPeek_(3)) {
      value = default;
      return false;
    }
    value = ConvertInt24_(
        new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, 3),
        0,
        isBigEndian);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekUInt24(out uint value) {
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= 3) {
      value = ConvertUInt24_(
          new ReadOnlySpan<byte>(this.windowArray_, pos, 3),
          0,
          isBigEndian);
      return true;
    }
    return this.TryPeekUInt24Slow_(isBigEndian, out value);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private bool TryPeekUInt24Slow_(bool isBigEndian, out uint value) {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var remaining = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (remaining < 3) {
        value = default;
        return false;
      }
      value = ConvertUInt24_(this.directMemory_.Span.Slice(pos, 3), 0, isBigEndian);
      return true;
    }
    if (!this.EnsureBufferedForPeek_(3)) {
      value = default;
      return false;
    }
    value = ConvertUInt24_(
        new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, 3),
        0,
        isBigEndian);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekInt32(out int value) {
    if (!this.TryPeekScalar_<int>(sizeof(int), out var raw)) {
      value = default;
      return false;
    }
    value = this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(raw)
        : raw;
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekUInt32(out uint value) {
    if (!this.TryPeekScalar_<uint>(sizeof(uint), out var raw)) {
      value = default;
      return false;
    }
    value = this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(raw)
        : raw;
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekInt64(out long value) {
    if (!this.TryPeekScalar_<long>(sizeof(long), out var raw)) {
      value = default;
      return false;
    }
    value = this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(raw)
        : raw;
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekUInt64(out ulong value) {
    if (!this.TryPeekScalar_<ulong>(sizeof(ulong), out var raw)) {
      value = default;
      return false;
    }
    value = this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(raw)
        : raw;
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekHalf(out float value) {
    if (!this.TryPeekUInt16(out var bits)) {
      value = default;
      return false;
    }
    value = ConvertHalf_(bits);
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekSingle(out float value) {
    if (!this.TryPeekScalar_<int>(sizeof(int), out var bits)) {
      value = default;
      return false;
    }
    if (this.isOppositeEndianness_) {
      bits = BinaryPrimitives.ReverseEndianness(bits);
    }
#if NET6_0_OR_GREATER
    value = BitConverter.Int32BitsToSingle(bits);
#else
    value = Unsafe.As<int, float>(ref bits);
#endif
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekDouble(out double value) {
    if (!this.TryPeekScalar_<long>(sizeof(long), out var bits)) {
      value = default;
      return false;
    }
    if (this.isOppositeEndianness_) {
      bits = BinaryPrimitives.ReverseEndianness(bits);
    }
#if NET6_0_OR_GREATER
    value = BitConverter.Int64BitsToDouble(bits);
#else
    value = Unsafe.As<long, double>(ref bits);
#endif
    return true;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryPeekBytes(Span<byte> dst) {
    if (dst.IsEmpty) {
      return true;
    }

    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= dst.Length) {
      new ReadOnlySpan<byte>(this.windowArray_, pos, dst.Length).CopyTo(dst);
      return true;
    }

    if (!this.HasRemainingBytes_(dst.Length)) {
      return false;
    }

    this.PeekBytesSlow_(dst);
    return true;
  }

  public bool TryReadULeb128(out ulong value) {
    if (!this.TryGetVarIntPeekSpan_(out var span)) {
      value = default;
      return false;
    }

    ulong result = 0;
    var shift = 0;
    for (var i = 0; i < span.Length && shift < 64; ++i) {
      var b = span[i];
      if (shift >= 63 && b > 0x01) {
        value = default;
        return false;
      }

      result |= ((ulong) (b & 0x7F)) << shift;
      if ((b & 0x80) == 0) {
        this.windowPos_ += i + 1;
        value = result;
        return true;
      }

      shift += 7;
    }

    value = default;
    return false;
  }

  public bool TryReadSLeb128(out long value) {
    if (!this.TryGetVarIntPeekSpan_(out var span)) {
      value = default;
      return false;
    }

    long result = 0;
    var shift = 0;
    for (var i = 0; i < span.Length && shift < 64; ++i) {
      var b = span[i];
      if (shift >= 63 && b != 0x00 && b != 0x7F) {
        value = default;
        return false;
      }

      result |= ((long) (b & 0x7F)) << shift;
      shift += 7;
      if ((b & 0x80) == 0) {
        if (shift < 64 && (b & 0x40) != 0) {
          result |= -1L << shift;
        }
        this.windowPos_ += i + 1;
        value = result;
        return true;
      }
    }

    value = default;
    return false;
  }

  public bool TryReadVlq(out ulong value) {
    if (!this.TryGetVarIntPeekSpan_(out var span)) {
      value = default;
      return false;
    }

    ulong result = 0;
    var byteCount = 0;
    for (var i = 0; i < span.Length; ++i) {
      if (result > (ulong.MaxValue >> 7)) {
        value = default;
        return false;
      }
      var b = span[i];
      result = (result << 7) | (ulong) (b & 0x7F);
      if ((b & 0x80) == 0) {
        this.windowPos_ += i + 1;
        value = result;
        return true;
      }
      if (++byteCount >= 10) {
        value = default;
        return false;
      }
    }

    value = default;
    return false;
  }

  private bool TryGetVarIntPeekSpan_(out ReadOnlySpan<byte> span) {
    if (this.hasDirectMemory_) {
      var rem = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + this.windowPos_);
      if (rem <= 0) {
        span = default;
        return false;
      }
      span = this.directMemory_.Span.Slice(this.windowPos_, (int) Math.Min(rem, 10L));
      return true;
    }

    if (this.windowAvailableEnd_ - this.windowPos_ < 10) {
      this.EnsureBufferedForPeek_(10);
    }
    var avail = this.windowAvailableEnd_ - this.windowPos_;
    if (avail <= 0) {
      span = default;
      return false;
    }
    span = new ReadOnlySpan<byte>(this.windowArray_, this.windowPos_, Math.Min(avail, 10));
    return true;
  }

  public bool TryReadZigZag32(out int value) {
    if (!this.TryGetVarIntPeekSpan_(out var span)) {
      value = default;
      return false;
    }

    ulong raw = 0;
    var shift = 0;
    for (var i = 0; i < span.Length && shift < 64; ++i) {
      var b = span[i];
      if (shift >= 63 && b > 0x01) {
        value = default;
        return false;
      }

      raw |= ((ulong) (b & 0x7F)) << shift;
      if ((b & 0x80) == 0) {
        if (raw > uint.MaxValue) {
          value = default;
          return false;
        }
        this.windowPos_ += i + 1;
        var u = (uint) raw;
        value = unchecked((int) ((u >> 1) ^ (uint) -(int) (u & 1u)));
        return true;
      }

      shift += 7;
    }

    value = default;
    return false;
  }

  public bool TryReadZigZag64(out long value) {
    if (!this.TryReadULeb128(out var u)) {
      value = default;
      return false;
    }

    value = unchecked((long) ((u >> 1) ^ (ulong) (-(long) (u & 1UL))));
    return true;
  }

  public bool TryReadDecimal(out decimal value) {
    if (!this.HasRemainingBytes_(16)) {
      value = default;
      return false;
    }
    value = this.ReadDecimal();
    return true;
  }

  public bool TryReadUNorm8(out float value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) {
      value = default;
      return false;
    }
    value = this.ReadUNorm8();
    return true;
  }

  public bool TryReadSNorm8(out float value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) {
      value = default;
      return false;
    }
    value = this.ReadSNorm8();
    return true;
  }

  public bool TryReadUNorm16(out float value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) {
      value = default;
      return false;
    }
    value = this.ReadUNorm16();
    return true;
  }

  public bool TryReadSNorm16(out float value) {
    if (!this.HasRemainingBytes_(sizeof(short))) {
      value = default;
      return false;
    }
    value = this.ReadSNorm16();
    return true;
  }

  public ulong PeekULeb128() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.ReadULeb128(); } finally { this.Position = pos; }
  }

  public long PeekSLeb128() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.ReadSLeb128(); } finally { this.Position = pos; }
  }

  public ulong PeekVlq() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.ReadVlq(); } finally { this.Position = pos; }
  }

  public int PeekZigZag32() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(5);
    }
    var pos = this.Position;
    try { return this.ReadZigZag32(); } finally { this.Position = pos; }
  }

  public long PeekZigZag64() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.ReadZigZag64(); } finally { this.Position = pos; }
  }

  public decimal PeekDecimal() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(16);
    }
    var pos = this.Position;
    try { return this.ReadDecimal(); } finally { this.Position = pos; }
  }

  public float PeekUNorm8() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(1);
    }
    var pos = this.Position;
    try { return this.ReadUNorm8(); } finally { this.Position = pos; }
  }

  public float PeekSNorm8() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(1);
    }
    var pos = this.Position;
    try { return this.ReadSNorm8(); } finally { this.Position = pos; }
  }

  public float PeekUNorm16() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(2);
    }
    var pos = this.Position;
    try { return this.ReadUNorm16(); } finally { this.Position = pos; }
  }

  public float PeekSNorm16() {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(2);
    }
    var pos = this.Position;
    try { return this.ReadSNorm16(); } finally { this.Position = pos; }
  }

  public bool TryPeekULeb128(out ulong value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.TryReadULeb128(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekSLeb128(out long value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.TryReadSLeb128(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekVlq(out ulong value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.TryReadVlq(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekZigZag32(out int value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(5);
    }
    var pos = this.Position;
    try { return this.TryReadZigZag32(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekZigZag64(out long value) {
    if (!this.isSeekable_) {
      this.EnsureBufferedForPeek_(10);
    }
    var pos = this.Position;
    try { return this.TryReadZigZag64(out value); } finally { this.Position = pos; }
  }

  public bool TryPeekDecimal(out decimal value) {
    if (!this.HasRemainingBytes_(16)) { value = default; return false; }
    value = this.PeekDecimal();
    return true;
  }

  public bool TryPeekUNorm8(out float value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) { value = default; return false; }
    value = this.PeekUNorm8();
    return true;
  }

  public bool TryPeekSNorm8(out float value) {
    if (!this.HasRemainingBytes_(sizeof(byte))) { value = default; return false; }
    value = this.PeekSNorm8();
    return true;
  }

  public bool TryPeekUNorm16(out float value) {
    if (!this.HasRemainingBytes_(sizeof(ushort))) { value = default; return false; }
    value = this.PeekUNorm16();
    return true;
  }

  public bool TryPeekSNorm16(out float value) {
    if (!this.HasRemainingBytes_(sizeof(short))) { value = default; return false; }
    value = this.PeekSNorm16();
    return true;
  }
}
