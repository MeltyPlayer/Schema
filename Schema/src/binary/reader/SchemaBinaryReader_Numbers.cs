using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using CommunityToolkit.HighPerformance;

using schema.util.streams;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private T ReadScalarSpan_<T>(int size) where T : unmanaged {
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= size) {
      this.windowPos_ = pos + size;
#if NET8_0_OR_GREATER
      return Unsafe.ReadUnaligned<T>(
          ref Unsafe.Add(
              ref MemoryMarshal.GetArrayDataReference(this.windowArray_),
              pos));
#else
      return Unsafe.ReadUnaligned<T>(ref this.windowArray_[pos]);
#endif
    }

    return this.ReadScalarSpanSlow_<T>(size);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private T ReadScalarSpanSlow_<T>(int size) where T : unmanaged {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var remaining = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (size > remaining) {
        this.ThrowInsufficientBytes_(size, remaining);
      }
      this.windowPos_ = pos + size;
      return Unsafe.ReadUnaligned<T>(
          ref MemoryMarshal.GetReference(
              this.directMemory_.Span.Slice(pos, size)));
    }

    Span<byte> buf = stackalloc byte[size];
    this.ReadBytesSlow_(buf);
    return Unsafe.ReadUnaligned<T>(ref buf[0]);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void ReadMultiByteElements_<T>(Span<T> dst) where T : unmanaged {
    if (dst.IsEmpty) {
      return;
    }

    var byteSpan = dst.AsBytes();
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= byteSpan.Length) {
      var src = new ReadOnlySpan<byte>(this.windowArray_, pos, byteSpan.Length);
      this.windowPos_ = pos + byteSpan.Length;
      CopyOrReverseElements_<T>(src, dst, this.isOppositeEndianness_);
      return;
    }

#if NET8_0_OR_GREATER
    if (this.hasDirectMemory_ &&
        this.TryReadFixedSpan(byteSpan.Length, out var directSrc)) {
      CopyOrReverseElements_<T>(directSrc, dst, this.isOppositeEndianness_);
      return;
    }
#endif

    this.ReadBytesSlow_(byteSpan);
    if (this.isOppositeEndianness_) {
      SpanElementReverser.ReverseElementsStatic(byteSpan, Unsafe.SizeOf<T>());
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static void CopyOrReverseElements_<T>(
      ReadOnlySpan<byte> src,
      Span<T> dst,
      bool reverse) where T : unmanaged {
    var byteDst = dst.AsBytes();
    if (!reverse) {
      src.CopyTo(byteDst);
      return;
    }

#if NET8_0_OR_GREATER
    var elemSize = Unsafe.SizeOf<T>();
    if (elemSize == 2) {
      BinaryPrimitives.ReverseEndianness(
          MemoryMarshal.Cast<byte, short>(src),
          MemoryMarshal.Cast<byte, short>(byteDst));
      return;
    }
    if (elemSize == 4) {
      BinaryPrimitives.ReverseEndianness(
          MemoryMarshal.Cast<byte, int>(src),
          MemoryMarshal.Cast<byte, int>(byteDst));
      return;
    }
    if (elemSize == 8) {
      BinaryPrimitives.ReverseEndianness(
          MemoryMarshal.Cast<byte, long>(src),
          MemoryMarshal.Cast<byte, long>(byteDst));
      return;
    }
#endif

    src.CopyTo(byteDst);
    SpanElementReverser.ReverseElementsStatic(byteDst, Unsafe.SizeOf<T>());
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertByte(byte expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadByte());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  byte IDataReader.ReadByte() => this.ReadByte();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  byte IReadableStream.ReadByte() => this.ReadByte();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public byte ReadByte() {
    var pos = this.windowPos_;
    if (pos < this.windowAvailableEnd_) {
      this.windowPos_ = pos + 1;
#if NET8_0_OR_GREATER
      return Unsafe.Add(
          ref MemoryMarshal.GetArrayDataReference(this.windowArray_),
          pos);
#else
      return this.windowArray_[pos];
#endif
    }

    return this.ReadByteSlow_();
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private byte ReadByteSlow_() {
    if (this.hasDirectMemory_) {
      var pos = this.windowPos_;
      var remaining = this.currentScopeEnd_ - (this.windowBaseAbsPos_ + pos);
      if (remaining < 1) {
        this.ThrowInsufficientBytes_(1, remaining);
      }
      this.windowPos_ = pos + 1;
      return this.directMemory_.Span[pos];
    }

    Span<byte> b = stackalloc byte[1];
    this.ReadBytesSlow_(b);
    return b[0];
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public byte[] ReadBytes(long count) {
    this.AssertCanReadElements_(count, sizeof(byte));
    var newArray = AllocateUninitializedArray_<byte>(checked((int) count));
    this.ReadBytes(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadBytes(Span<byte> dst) => this.ReadBytesCore_(dst);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSByte(sbyte expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadSByte());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public sbyte ReadSByte() => (sbyte) this.ReadByte();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public sbyte[] ReadSBytes(long count) {
    this.AssertCanReadElements_(count, sizeof(sbyte));
    var newArray = AllocateUninitializedArray_<sbyte>(checked((int) count));
    this.ReadSBytes(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSBytes(Span<sbyte> dst) => this.ReadBytesCore_(dst.AsBytes());


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertInt16(short expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public short ReadInt16() {
    var val = this.ReadScalarSpan_<short>(sizeof(short));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public short[] ReadInt16s(long count) {
    this.AssertCanReadElements_(count, sizeof(short));
    var newArray = AllocateUninitializedArray_<short>(checked((int) count));
    this.ReadInt16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadInt16s(Span<short> dst) => this.ReadMultiByteElements_(dst);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUInt16(ushort expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ushort ReadUInt16() {
    var val = this.ReadScalarSpan_<ushort>(sizeof(ushort));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ushort[] ReadUInt16s(long count) {
    this.AssertCanReadElements_(count, sizeof(ushort));
    var newArray = AllocateUninitializedArray_<ushort>(checked((int) count));
    this.ReadUInt16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUInt16s(Span<ushort> dst) => this.ReadMultiByteElements_(dst);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertInt32(int expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt32());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int ReadInt32() {
    var val = this.ReadScalarSpan_<int>(sizeof(int));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int[] ReadInt32s(long count) {
    this.AssertCanReadElements_(count, sizeof(int));
    var newArray = AllocateUninitializedArray_<int>(checked((int) count));
    this.ReadInt32s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadInt32s(Span<int> dst) => this.ReadMultiByteElements_(dst);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUInt32(uint expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt32());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint ReadUInt32() {
    var val = this.ReadScalarSpan_<uint>(sizeof(uint));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint[] ReadUInt32s(long count) {
    this.AssertCanReadElements_(count, sizeof(uint));
    var newArray = AllocateUninitializedArray_<uint>(checked((int) count));
    this.ReadUInt32s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUInt32s(Span<uint> dst) => this.ReadMultiByteElements_(dst);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertInt64(long expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt64());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long ReadInt64() {
    var val = this.ReadScalarSpan_<long>(sizeof(long));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long[] ReadInt64s(long count) {
    this.AssertCanReadElements_(count, sizeof(long));
    var newArray = AllocateUninitializedArray_<long>(checked((int) count));
    this.ReadInt64s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadInt64s(Span<long> dst) {
    var byteSpan = dst.AsBytes();
    this.ReadBytesCore_(byteSpan);
    if (this.isOppositeEndianness_) {
      SpanElementReverser.ReverseElementsStatic(byteSpan, sizeof(long));
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUInt64(ulong expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt64());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ulong ReadUInt64() {
    var val = this.ReadScalarSpan_<ulong>(sizeof(ulong));
    return this.isOppositeEndianness_
        ? BinaryPrimitives.ReverseEndianness(val)
        : val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ulong[] ReadUInt64s(long count) {
    this.AssertCanReadElements_(count, sizeof(ulong));
    var newArray = AllocateUninitializedArray_<ulong>(checked((int) count));
    this.ReadUInt64s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUInt64s(Span<ulong> dst) => this.ReadMultiByteElements_(dst);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSingle(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadSingle());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadSingle() {
    var bits = this.ReadScalarSpan_<int>(sizeof(int));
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
  public float[] ReadSingles(long count) {
    this.AssertCanReadElements_(count, sizeof(float));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadSingles(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSingles(Span<float> dst) => this.ReadMultiByteElements_(dst);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertDouble(double expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadDouble());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public double ReadDouble() {
    var bits = this.ReadScalarSpan_<long>(sizeof(long));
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
  public double[] ReadDoubles(long count) {
    this.AssertCanReadElements_(count, sizeof(double));
    var newArray = AllocateUninitializedArray_<double>(checked((int) count));
    this.ReadDoubles(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadDoubles(Span<double> dst) => this.ReadMultiByteElements_(dst);

  public long ReadInt64(IntegerType integerType)
    => integerType switch {
        IntegerType.Byte     => this.ReadByte(),
        IntegerType.SByte    => this.ReadSByte(),
        IntegerType.Int16    => this.ReadInt16(),
        IntegerType.UInt16   => this.ReadUInt16(),
        IntegerType.Int24    => this.ReadInt24(),
        IntegerType.UInt24   => this.ReadUInt24(),
        IntegerType.Int32    => this.ReadInt32(),
        IntegerType.UInt32   => this.ReadUInt32(),
        IntegerType.Int64    => this.ReadInt64(),
        IntegerType.UInt64   => unchecked((long) this.ReadUInt64()),
        IntegerType.ULeb128  => unchecked((long) this.ReadULeb128()),
        IntegerType.SLeb128  => this.ReadSLeb128(),
        IntegerType.Vlq      => unchecked((long) this.ReadVlq()),
        IntegerType.ZigZag32 => this.ReadZigZag32(),
        IntegerType.ZigZag64 => this.ReadZigZag64(),
        _ => throw new ArgumentOutOfRangeException(
            nameof(integerType), integerType, null),
    };

  public void AssertInt64(IntegerType integerType, long expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt64(integerType));

  public ulong ReadUInt64(IntegerType integerType)
    => integerType switch {
        IntegerType.Byte     => this.ReadByte(),
        IntegerType.SByte    => unchecked((ulong) this.ReadSByte()),
        IntegerType.Int16    => unchecked((ulong) this.ReadInt16()),
        IntegerType.UInt16   => this.ReadUInt16(),
        IntegerType.Int24    => unchecked((ulong) this.ReadInt24()),
        IntegerType.UInt24   => this.ReadUInt24(),
        IntegerType.Int32    => unchecked((ulong) this.ReadInt32()),
        IntegerType.UInt32   => this.ReadUInt32(),
        IntegerType.Int64    => unchecked((ulong) this.ReadInt64()),
        IntegerType.UInt64   => this.ReadUInt64(),
        IntegerType.ULeb128  => this.ReadULeb128(),
        IntegerType.SLeb128  => unchecked((ulong) this.ReadSLeb128()),
        IntegerType.Vlq      => this.ReadVlq(),
        IntegerType.ZigZag32 => unchecked((ulong) this.ReadZigZag32()),
        IntegerType.ZigZag64 => unchecked((ulong) this.ReadZigZag64()),
        _ => throw new ArgumentOutOfRangeException(
            nameof(integerType), integerType, null),
    };

  public void AssertUInt64(IntegerType integerType, ulong expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt64(integerType));
}
