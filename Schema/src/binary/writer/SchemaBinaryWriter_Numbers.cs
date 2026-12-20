using System;
using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteByte(byte value) => this.impl_.WriteByte(value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteBytes(ReadOnlySpan<byte> values)
    => this.impl_.WriteBytes(values);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteBytesAndFlip(ReadOnlySpan<byte> values, int stride)
    => this.impl_.WriteBytesAndFlip(values, stride);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteBytesAndFlipUnconditional(ReadOnlySpan<byte> values, int stride)
    => this.impl_.WriteBytesAndFlipUnconditional(values, stride);

#if NET8_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetWriteSpan(int byteCount, out Span<byte> span)
    => this.impl_.TryGetWriteSpan(byteCount, out span);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AdvanceWriteSpan(int byteCount)
    => this.impl_.AdvanceWriteSpan(byteCount);
#endif

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteZeros(uint count) => this.WriteRepeated(0, count);

  public void WriteRepeated(byte value, uint count) {
    if (count == 0) {
      return;
    }

    this.impl_.Fill(count, value);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSByte(sbyte value)
    => this.impl_.WriteByte(unchecked((byte) value));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSBytes(ReadOnlySpan<sbyte> values)
    => this.impl_.WriteAndFlip(values);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt16(short value)
    => this.impl_.WriteScalar2(unchecked((ushort) value));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt16s(ReadOnlySpan<short> values)
    => this.impl_.WriteAndFlip(values);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt16(ushort value)
    => this.impl_.WriteScalar2(value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt16s(ReadOnlySpan<ushort> values)
    => this.impl_.WriteAndFlip(values);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt32(int value)
    => this.impl_.WriteScalar4(unchecked((uint) value));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt32s(ReadOnlySpan<int> values)
    => this.impl_.WriteAndFlip(values);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt32(uint value)
    => this.impl_.WriteScalar4(value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt32s(ReadOnlySpan<uint> values)
    => this.impl_.WriteAndFlip(values);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt64(long value)
    => this.impl_.WriteScalar8(unchecked((ulong) value));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteInt64s(ReadOnlySpan<long> values)
    => this.impl_.WriteAndFlip(values);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt64(ulong value)
    => this.impl_.WriteScalar8(value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteUInt64s(ReadOnlySpan<ulong> values)
    => this.impl_.WriteAndFlip(values);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSingle(float value)
    => this.impl_.WriteScalar4(Unsafe.As<float, uint>(ref value));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteSingles(ReadOnlySpan<float> values)
    => this.impl_.WriteAndFlip(values);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteDouble(double value)
    => this.impl_.WriteScalar8(Unsafe.As<double, ulong>(ref value));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteDoubles(ReadOnlySpan<double> values)
    => this.impl_.WriteAndFlip(values);

  public void WriteInt64(IntegerType integerType, long value) {
    switch (integerType) {
      case IntegerType.Byte:     this.WriteByte((byte) value); break;
      case IntegerType.SByte:    this.WriteSByte((sbyte) value); break;
      case IntegerType.Int16:    this.WriteInt16((short) value); break;
      case IntegerType.UInt16:   this.WriteUInt16((ushort) value); break;
      case IntegerType.Int24:    this.WriteInt24((int) value); break;
      case IntegerType.UInt24:   this.WriteUInt24((uint) value); break;
      case IntegerType.Int32:    this.WriteInt32((int) value); break;
      case IntegerType.UInt32:   this.WriteUInt32((uint) value); break;
      case IntegerType.Int64:    this.WriteInt64(value); break;
      case IntegerType.UInt64:   this.WriteUInt64(unchecked((ulong) value)); break;
      case IntegerType.ULeb128:  this.WriteULeb128(unchecked((ulong) value)); break;
      case IntegerType.SLeb128:  this.WriteSLeb128(value); break;
      case IntegerType.Vlq:      this.WriteVlq(unchecked((ulong) value)); break;
      case IntegerType.ZigZag32: this.WriteZigZag32((int) value); break;
      case IntegerType.ZigZag64: this.WriteZigZag64(value); break;
      default:
        throw new ArgumentOutOfRangeException(
            nameof(integerType), integerType, null);
    }
  }

  public void WriteUInt64(IntegerType integerType, ulong value) {
    switch (integerType) {
      case IntegerType.Byte:     this.WriteByte((byte) value); break;
      case IntegerType.SByte:    this.WriteSByte((sbyte) value); break;
      case IntegerType.Int16:    this.WriteInt16((short) value); break;
      case IntegerType.UInt16:   this.WriteUInt16((ushort) value); break;
      case IntegerType.Int24:    this.WriteInt24((int) value); break;
      case IntegerType.UInt24:   this.WriteUInt24((uint) value); break;
      case IntegerType.Int32:    this.WriteInt32((int) value); break;
      case IntegerType.UInt32:   this.WriteUInt32((uint) value); break;
      case IntegerType.Int64:    this.WriteInt64(unchecked((long) value)); break;
      case IntegerType.UInt64:   this.WriteUInt64(value); break;
      case IntegerType.ULeb128:  this.WriteULeb128(value); break;
      case IntegerType.SLeb128:  this.WriteSLeb128(unchecked((long) value)); break;
      case IntegerType.Vlq:      this.WriteVlq(value); break;
      case IntegerType.ZigZag32: this.WriteZigZag32((int) value); break;
      case IntegerType.ZigZag64: this.WriteZigZag64(unchecked((long) value)); break;
      default:
        throw new ArgumentOutOfRangeException(
            nameof(integerType), integerType, null);
    }
  }
}