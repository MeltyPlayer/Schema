using System;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
#if NET8_0_OR_GREATER
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
#endif

using CommunityToolkit.HighPerformance;

using schema.util;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static T[] AllocateUninitializedArray_<T>(int count)
      where T : unmanaged
#if NET5_0_OR_GREATER
    => count == 0 ? Array.Empty<T>() : GC.AllocateUninitializedArray<T>(count);
#else
    => count == 0 ? Array.Empty<T>() : new T[count];
#endif

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertInt24(int expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt24());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int ReadInt24() {
    var pos = this.windowPos_;
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    if (this.windowAvailableEnd_ - pos >= 3) {
      this.windowPos_ = pos + 3;
      var span = new ReadOnlySpan<byte>(this.windowArray_, pos, 3);
      return SchemaBinaryReader.ConvertInt24_(span, 0, isBigEndian);
    }

    return this.ReadInt24Slow_(isBigEndian);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private int ReadInt24Slow_(bool isBigEndian) {
    Span<byte> buffer = stackalloc byte[3];
    this.ReadBytesSlow_(buffer);
    return SchemaBinaryReader.ConvertInt24_(buffer, 0, isBigEndian);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int[] ReadInt24s(long count) {
    this.AssertCanReadElements_(count, 3);
    var newArray = AllocateUninitializedArray_<int>(checked((int) count));
    this.ReadInt24s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadInt24s(Span<int> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    var needed = dst.Length * 3;
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= needed) {
      DecodeInt24s_(new ReadOnlySpan<byte>(this.windowArray_, pos, needed), dst, isBigEndian);
      this.windowPos_ = pos + needed;
      return;
    }

#if NET8_0_OR_GREATER
    if (this.hasDirectMemory_ && this.TryReadFixedSpan(needed, out var directSrc)) {
      DecodeInt24s_(directSrc, dst, isBigEndian);
      return;
    }
#endif

    // Store raw 3-byte records at the tail [dst.Length .. 4*dst.Length) and decode
    // forward; write offset (4*i) always trails read offset (dst.Length + 3*i).
    var rawBytes = dst.AsBytes().Slice(dst.Length);
    this.ReadBytesSlow_(rawBytes);
    DecodeInt24s_(rawBytes, dst, isBigEndian);
  }

  private static void DecodeInt24s_(
      ReadOnlySpan<byte> src,
      Span<int> dst,
      bool isBigEndian) {
    var count = dst.Length;
    ref var srcRef = ref MemoryMarshal.GetReference(src);
    ref var dstRef = ref MemoryMarshal.GetReference(dst);
    var offset = 0;
    var limit = count - 1;
    if (isBigEndian) {
      for (var i = 0; i < limit; ++i) {
        var raw = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref srcRef, offset));
        offset += 3;
        Unsafe.Add(ref dstRef, i) = ((int) ReverseUInt32_(raw)) >> 8;
      }
    } else {
      for (var i = 0; i < limit; ++i) {
        var raw = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref srcRef, offset));
        offset += 3;
        Unsafe.Add(ref dstRef, i) = ((int) (raw << 8)) >> 8;
      }
    }

    Unsafe.Add(ref dstRef, limit) = ConvertInt24_(src, limit, isBigEndian);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUInt24(uint expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt24());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint ReadUInt24() {
    var pos = this.windowPos_;
    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    if (this.windowAvailableEnd_ - pos >= 3) {
      this.windowPos_ = pos + 3;
      var span = new ReadOnlySpan<byte>(this.windowArray_, pos, 3);
      return SchemaBinaryReader.ConvertUInt24_(span, 0, isBigEndian);
    }

    return this.ReadUInt24Slow_(isBigEndian);
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private uint ReadUInt24Slow_(bool isBigEndian) {
    Span<byte> buffer = stackalloc byte[3];
    this.ReadBytesSlow_(buffer);
    return SchemaBinaryReader.ConvertUInt24_(buffer, 0, isBigEndian);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint[] ReadUInt24s(long count) {
    this.AssertCanReadElements_(count, 3);
    var newArray = AllocateUninitializedArray_<uint>(checked((int) count));
    this.ReadUInt24s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUInt24s(Span<uint> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var isBigEndian = this.currentEndianness_ == Endianness.BigEndian;
    var needed = dst.Length * 3;
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= needed) {
      DecodeUInt24s_(new ReadOnlySpan<byte>(this.windowArray_, pos, needed), dst, isBigEndian);
      this.windowPos_ = pos + needed;
      return;
    }

#if NET8_0_OR_GREATER
    if (this.hasDirectMemory_ && this.TryReadFixedSpan(needed, out var directSrc)) {
      DecodeUInt24s_(directSrc, dst, isBigEndian);
      return;
    }
#endif

    var rawBytes = dst.AsBytes().Slice(dst.Length);
    this.ReadBytesSlow_(rawBytes);
    DecodeUInt24s_(rawBytes, dst, isBigEndian);
  }

  private static void DecodeUInt24s_(
      ReadOnlySpan<byte> src,
      Span<uint> dst,
      bool isBigEndian) {
    var count = dst.Length;
    ref var srcRef = ref MemoryMarshal.GetReference(src);
    ref var dstRef = ref MemoryMarshal.GetReference(dst);
    var offset = 0;
    var limit = count - 1;
    if (isBigEndian) {
      for (var i = 0; i < limit; ++i) {
        var raw = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref srcRef, offset));
        offset += 3;
        Unsafe.Add(ref dstRef, i) = ReverseUInt32_(raw) >> 8;
      }
    } else {
      for (var i = 0; i < limit; ++i) {
        var raw = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref srcRef, offset));
        offset += 3;
        Unsafe.Add(ref dstRef, i) = raw & 0x00FFFFFFu;
      }
    }

    Unsafe.Add(ref dstRef, limit) = ConvertUInt24_(src, limit, isBigEndian);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static uint ReverseUInt32_(uint v) => BinaryPrimitives.ReverseEndianness(v);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertHalf(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadHalf());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadHalf()
    => SchemaBinaryReader.ConvertHalf_(this.ReadUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadHalves(long count) {
    this.AssertCanReadElements_(count, sizeof(ushort));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadHalves(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadHalves(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var needed = dst.Length * sizeof(ushort);
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= needed) {
      DecodeHalves_(
          new ReadOnlySpan<byte>(this.windowArray_, pos, needed),
          dst,
          this.isOppositeEndianness_);
      this.windowPos_ = pos + needed;
      return;
    }

#if NET8_0_OR_GREATER
    if (this.hasDirectMemory_ && this.TryReadFixedSpan(needed, out var directSrc)) {
      DecodeHalves_(directSrc, dst, this.isOppositeEndianness_);
      return;
    }
#endif

    var shorts = dst.Cast<float, ushort>().Slice(dst.Length);
    this.ReadUInt16s(shorts);
    DecodeHalves_(MemoryMarshal.AsBytes(shorts), dst, reverse: false);
  }

  private static void DecodeHalves_(
      ReadOnlySpan<byte> srcBytes,
      Span<float> dst,
      bool reverse) {
    var i = 0;
    ref var srcRef = ref MemoryMarshal.GetReference(srcBytes);
    ref var dstRef = ref MemoryMarshal.GetReference(dst);
#if NET8_0_OR_GREATER
    if (Avx2.IsSupported) {
      var swapMask = Vector128.Create(
          (byte) 1, 0, 3, 2, 5, 4, 7, 6, 9, 8, 11, 10, 13, 12, 15, 14);
      var v0x8000 = Vector256.Create(0x8000);
      var v0x7FFF = Vector256.Create(0x7FFF);
      var v0x7C00 = Vector256.Create(0x7C00);
      var v0x1C000 = Vector256.Create(0x1C000);
      var vZero = Vector256<int>.Zero;
      var limit = dst.Length - 8;
      for (; i <= limit; i += 8) {
        var v = Vector128.LoadUnsafe(ref srcRef, (nuint) (i * 2));
        if (reverse) {
          v = Ssse3.Shuffle(v, swapMask);
        }

        var h = Avx2.ConvertToVector256Int32(v.AsUInt16());
        var em = Avx2.And(h, v0x7FFF);
        var exp = Avx2.And(em, v0x7C00);
        var isZero = Avx2.CompareEqual(em, vZero);
        var isNormal = Avx2.And(
            Avx2.CompareGreaterThan(exp, vZero),
            Avx2.CompareGreaterThan(v0x7C00, exp));
        var ok = Avx2.Or(isZero, isNormal);
        if (Avx2.MoveMask(ok.AsByte()) == -1) {
          var sign = Avx2.ShiftLeftLogical(Avx2.And(h, v0x8000), 16);
          var shifted = Avx2.ShiftLeftLogical(Avx2.Add(em, v0x1C000), 13);
          var bits = Avx2.Or(sign, Avx2.AndNot(isZero, shifted));
          bits.AsSingle().StoreUnsafe(ref dstRef, (nuint) i);
          continue;
        }

        for (var j = 0; j < 8; ++j) {
          var lane = i + j;
          var raw = Unsafe.ReadUnaligned<ushort>(
              ref Unsafe.Add(ref srcRef, lane * sizeof(ushort)));
          if (reverse) {
            raw = BinaryPrimitives.ReverseEndianness(raw);
          }
          Unsafe.Add(ref dstRef, lane) = SchemaBinaryReader.ConvertHalf_(raw);
        }
      }
    }
#endif
    for (; i < dst.Length; ++i) {
      var raw = Unsafe.ReadUnaligned<ushort>(
          ref Unsafe.Add(ref srcRef, i * sizeof(ushort)));
      if (reverse) {
        raw = BinaryPrimitives.ReverseEndianness(raw);
      }
      Unsafe.Add(ref dstRef, i) = SchemaBinaryReader.ConvertHalf_(raw);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSNorm8(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadSNorm8());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadSNorm8() => SchemaBinaryReader.ConvertSn8_(this.ReadByte());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadSNorm8s(long count) {
    this.AssertCanReadElements_(count, sizeof(byte));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadSNorm8s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSNorm8s(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= dst.Length) {
      DecodeSNorm8s_(new ReadOnlySpan<byte>(this.windowArray_, pos, dst.Length), dst);
      this.windowPos_ = pos + dst.Length;
      return;
    }

#if NET8_0_OR_GREATER
    if (this.hasDirectMemory_ && this.TryReadFixedSpan(dst.Length, out var directSrc)) {
      DecodeSNorm8s_(directSrc, dst);
      return;
    }
#endif

    var bytes = dst.AsBytes().Slice(dst.Length * 3);
    this.ReadBytesSlow_(bytes);
    DecodeSNorm8s_(bytes, dst);
  }

  private static void DecodeSNorm8s_(ReadOnlySpan<byte> src, Span<float> dst) {
    var i = 0;
    ref var srcRef = ref MemoryMarshal.GetReference(src);
    ref var dstRef = ref MemoryMarshal.GetReference(dst);
#if NET8_0_OR_GREATER
    if (Avx2.IsSupported) {
      var divisor = Vector256.Create(127f);
      var negOne = Vector256.Create(-1f);
      var limit = dst.Length - 8;
      for (; i <= limit; i += 8) {
        var raw64 = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref srcRef, i));
        var vSByte = Vector128.CreateScalar(raw64).AsSByte();
        var vInt = Avx2.ConvertToVector256Int32(vSByte);
        var vFloat = Avx.Divide(Avx.ConvertToVector256Single(vInt), divisor);
        Avx.Max(vFloat, negOne).StoreUnsafe(ref dstRef, (nuint) i);
      }
    }
#endif
    var lut = SN8_LUT_;
    for (; i < dst.Length; ++i) {
      Unsafe.Add(ref dstRef, i) = lut[Unsafe.Add(ref srcRef, i)];
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUNorm8(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadUNorm8());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadUNorm8() => SchemaBinaryReader.ConvertUn8_(this.ReadByte());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadUNorm8s(long count) {
    this.AssertCanReadElements_(count, sizeof(byte));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadUNorm8s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUNorm8s(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= dst.Length) {
      DecodeUNorm8s_(new ReadOnlySpan<byte>(this.windowArray_, pos, dst.Length), dst);
      this.windowPos_ = pos + dst.Length;
      return;
    }

#if NET8_0_OR_GREATER
    if (this.hasDirectMemory_ && this.TryReadFixedSpan(dst.Length, out var directSrc)) {
      DecodeUNorm8s_(directSrc, dst);
      return;
    }
#endif

    var bytes = dst.AsBytes().Slice(dst.Length * 3);
    this.ReadBytesSlow_(bytes);
    DecodeUNorm8s_(bytes, dst);
  }

  private static void DecodeUNorm8s_(ReadOnlySpan<byte> src, Span<float> dst) {
    var i = 0;
    ref var srcRef = ref MemoryMarshal.GetReference(src);
    ref var dstRef = ref MemoryMarshal.GetReference(dst);
#if NET8_0_OR_GREATER
    if (Avx2.IsSupported) {
      var divisor = Vector256.Create(255f);
      var limit = dst.Length - 8;
      for (; i <= limit; i += 8) {
        var raw64 = Unsafe.ReadUnaligned<ulong>(ref Unsafe.Add(ref srcRef, i));
        var vByte = Vector128.CreateScalar(raw64).AsByte();
        var vInt = Avx2.ConvertToVector256Int32(vByte);
        Avx.Divide(Avx.ConvertToVector256Single(vInt), divisor)
           .StoreUnsafe(ref dstRef, (nuint) i);
      }
    }
#endif
    var lut = UN8_LUT_;
    for (; i < dst.Length; ++i) {
      Unsafe.Add(ref dstRef, i) = lut[Unsafe.Add(ref srcRef, i)];
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSNorm16(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadSNorm16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadSNorm16()
    => SchemaBinaryReader.ConvertSn16_(this.ReadInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadSNorm16s(long count) {
    this.AssertCanReadElements_(count, sizeof(short));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadSNorm16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSNorm16s(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var needed = dst.Length * sizeof(short);
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= needed) {
      DecodeSNorm16s_(
          new ReadOnlySpan<byte>(this.windowArray_, pos, needed),
          dst,
          this.isOppositeEndianness_);
      this.windowPos_ = pos + needed;
      return;
    }

#if NET8_0_OR_GREATER
    if (this.hasDirectMemory_ && this.TryReadFixedSpan(needed, out var directSrc)) {
      DecodeSNorm16s_(directSrc, dst, this.isOppositeEndianness_);
      return;
    }
#endif

    var shorts = dst.Cast<float, short>().Slice(dst.Length);
    this.ReadInt16s(shorts);
    DecodeSNorm16s_(MemoryMarshal.AsBytes(shorts), dst, reverse: false);
  }

  private static void DecodeSNorm16s_(
      ReadOnlySpan<byte> srcBytes,
      Span<float> dst,
      bool reverse) {
    var i = 0;
    ref var srcRef = ref MemoryMarshal.GetReference(srcBytes);
    ref var dstRef = ref MemoryMarshal.GetReference(dst);
#if NET8_0_OR_GREATER
    if (Avx2.IsSupported) {
      var swapMask = Vector128.Create(
          (byte) 1, 0, 3, 2, 5, 4, 7, 6, 9, 8, 11, 10, 13, 12, 15, 14);
      var divisor = Vector256.Create(32767f);
      var negOne = Vector256.Create(-1f);
      var limit = dst.Length - 8;
      for (; i <= limit; i += 8) {
        var v = Vector128.LoadUnsafe(ref srcRef, (nuint) (i * 2));
        if (reverse) {
          v = Ssse3.Shuffle(v, swapMask);
        }
        var vInt = Avx2.ConvertToVector256Int32(v.AsInt16());
        var vFloat = Avx.Divide(Avx.ConvertToVector256Single(vInt), divisor);
        Avx.Max(vFloat, negOne).StoreUnsafe(ref dstRef, (nuint) i);
      }
    }
#endif
    for (; i < dst.Length; ++i) {
      var raw = Unsafe.ReadUnaligned<short>(
          ref Unsafe.Add(ref srcRef, i * sizeof(short)));
      if (reverse) {
        raw = BinaryPrimitives.ReverseEndianness(raw);
      }
      Unsafe.Add(ref dstRef, i) = SchemaBinaryReader.ConvertSn16_(raw);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUNorm16(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadUNorm16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadUNorm16()
    => SchemaBinaryReader.ConvertUn16_(this.ReadUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadUNorm16s(long count) {
    this.AssertCanReadElements_(count, sizeof(ushort));
    var newArray = AllocateUninitializedArray_<float>(checked((int) count));
    this.ReadUNorm16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUNorm16s(Span<float> dst) {
    if (dst.IsEmpty) {
      return;
    }

    var needed = dst.Length * sizeof(ushort);
    var pos = this.windowPos_;
    if (this.windowAvailableEnd_ - pos >= needed) {
      DecodeUNorm16s_(
          new ReadOnlySpan<byte>(this.windowArray_, pos, needed),
          dst,
          this.isOppositeEndianness_);
      this.windowPos_ = pos + needed;
      return;
    }

#if NET8_0_OR_GREATER
    if (this.hasDirectMemory_ && this.TryReadFixedSpan(needed, out var directSrc)) {
      DecodeUNorm16s_(directSrc, dst, this.isOppositeEndianness_);
      return;
    }
#endif

    var shorts = dst.Cast<float, ushort>().Slice(dst.Length);
    this.ReadUInt16s(shorts);
    DecodeUNorm16s_(MemoryMarshal.AsBytes(shorts), dst, reverse: false);
  }

  private static void DecodeUNorm16s_(
      ReadOnlySpan<byte> srcBytes,
      Span<float> dst,
      bool reverse) {
    var i = 0;
    ref var srcRef = ref MemoryMarshal.GetReference(srcBytes);
    ref var dstRef = ref MemoryMarshal.GetReference(dst);
#if NET8_0_OR_GREATER
    if (Avx2.IsSupported) {
      var swapMask = Vector128.Create(
          (byte) 1, 0, 3, 2, 5, 4, 7, 6, 9, 8, 11, 10, 13, 12, 15, 14);
      var divisor = Vector256.Create(65535f);
      var limit = dst.Length - 8;
      for (; i <= limit; i += 8) {
        var v = Vector128.LoadUnsafe(ref srcRef, (nuint) (i * 2));
        if (reverse) {
          v = Ssse3.Shuffle(v, swapMask);
        }
        var vInt = Avx2.ConvertToVector256Int32(v.AsUInt16());
        Avx.Divide(Avx.ConvertToVector256Single(vInt), divisor)
           .StoreUnsafe(ref dstRef, (nuint) i);
      }
    }
#endif
    for (; i < dst.Length; ++i) {
      var raw = Unsafe.ReadUnaligned<ushort>(
          ref Unsafe.Add(ref srcRef, i * sizeof(ushort)));
      if (reverse) {
        raw = BinaryPrimitives.ReverseEndianness(raw);
      }
      Unsafe.Add(ref dstRef, i) = SchemaBinaryReader.ConvertUn16_(raw);
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertULeb128(ulong expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadULeb128());

  public ulong ReadULeb128() {
    ulong result = 0;
    var shift = 0;
    var pos = this.windowPos_;
    var availEnd = this.windowAvailableEnd_;
    var bytes = this.windowArray_;
    while (pos < availEnd) {
      var b = bytes[pos++];
      if (shift >= 63 && b > 0x01) {
        this.windowPos_ = pos;
        throw new OverflowException("ULeb128 value exceeds 64-bit range.");
      }

      result |= ((ulong) (b & 0x7F)) << shift;
      if ((b & 0x80) == 0) {
        this.windowPos_ = pos;
        return result;
      }

      shift += 7;
    }

    this.windowPos_ = pos;
    if (this.hasDirectMemory_) {
      var directSpan = this.directMemory_.Span;
      var end = (int) Math.Min(
          (long) directSpan.Length,
          this.currentScopeEnd_ - this.windowBaseAbsPos_);
      while (pos < end) {
        var b = directSpan[pos++];
        if (shift >= 63 && b > 0x01) {
          this.windowPos_ = pos;
          throw new OverflowException("ULeb128 value exceeds 64-bit range.");
        }

        result |= ((ulong) (b & 0x7F)) << shift;
        if ((b & 0x80) == 0) {
          this.windowPos_ = pos;
          return result;
        }

        shift += 7;
      }

      this.windowPos_ = pos;
    }

    while (true) {
      var b = this.ReadByte();
      if (shift >= 63 && b > 0x01) {
        throw new OverflowException("ULeb128 value exceeds 64-bit range.");
      }

      result |= ((ulong) (b & 0x7F)) << shift;
      if ((b & 0x80) == 0) {
        return result;
      }

      shift += 7;
    }
  }

  public ulong[] ReadULeb128s(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<ulong>(checked((int) count));
    this.ReadULeb128s(array);
    return array;
  }

  public void ReadULeb128s(Span<ulong> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadULeb128();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSLeb128(long expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadSLeb128());

  public long ReadSLeb128() {
    long result = 0;
    var shift = 0;
    byte b = 0;
    var pos = this.windowPos_;
    var availEnd = this.windowAvailableEnd_;
    var bytes = this.windowArray_;
    while (pos < availEnd) {
      b = bytes[pos++];
      if (shift >= 63 && b != 0x00 && b != 0x7F) {
        this.windowPos_ = pos;
        throw new OverflowException("SLeb128 value exceeds 64-bit range.");
      }

      result |= ((long) (b & 0x7F)) << shift;
      shift += 7;
      if ((b & 0x80) == 0) {
        this.windowPos_ = pos;
        if (shift < 64 && (b & 0x40) != 0) {
          result |= -1L << shift;
        }
        return result;
      }
    }

    this.windowPos_ = pos;
    if (this.hasDirectMemory_) {
      var directSpan = this.directMemory_.Span;
      var end = (int) Math.Min(
          (long) directSpan.Length,
          this.currentScopeEnd_ - this.windowBaseAbsPos_);
      while (pos < end) {
        b = directSpan[pos++];
        if (shift >= 63 && b != 0x00 && b != 0x7F) {
          this.windowPos_ = pos;
          throw new OverflowException("SLeb128 value exceeds 64-bit range.");
        }

        result |= ((long) (b & 0x7F)) << shift;
        shift += 7;
        if ((b & 0x80) == 0) {
          this.windowPos_ = pos;
          if (shift < 64 && (b & 0x40) != 0) {
            result |= -1L << shift;
          }
          return result;
        }
      }

      this.windowPos_ = pos;
    }

    while (true) {
      b = this.ReadByte();
      if (shift >= 63 && b != 0x00 && b != 0x7F) {
        throw new OverflowException("SLeb128 value exceeds 64-bit range.");
      }

      result |= ((long) (b & 0x7F)) << shift;
      shift += 7;
      if ((b & 0x80) == 0) {
        break;
      }
    }

    if (shift < 64 && (b & 0x40) != 0) {
      result |= -1L << shift;
    }

    return result;
  }

  public long[] ReadSLeb128s(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<long>(checked((int) count));
    this.ReadSLeb128s(array);
    return array;
  }

  public void ReadSLeb128s(Span<long> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadSLeb128();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertVlq(ulong expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadVlq());

  public ulong ReadVlq() {
    ulong result = 0;
    var byteCount = 0;
    var pos = this.windowPos_;
    var availEnd = this.windowAvailableEnd_;
    var bytes = this.windowArray_;
    while (pos < availEnd) {
      var b = bytes[pos++];
      if (result > (ulong.MaxValue >> 7)) {
        this.windowPos_ = pos;
        throw new OverflowException("VLQ value exceeds 64-bit range.");
      }

      result = (result << 7) | (ulong) (b & 0x7F);
      if ((b & 0x80) == 0) {
        this.windowPos_ = pos;
        return result;
      }

      if (++byteCount >= 10) {
        this.windowPos_ = pos;
        throw new OverflowException("VLQ value exceeds 64-bit range.");
      }
    }

    this.windowPos_ = pos;
    if (this.hasDirectMemory_) {
      var directSpan = this.directMemory_.Span;
      var end = (int) Math.Min(
          (long) directSpan.Length,
          this.currentScopeEnd_ - this.windowBaseAbsPos_);
      while (pos < end) {
        var b = directSpan[pos++];
        if (result > (ulong.MaxValue >> 7)) {
          this.windowPos_ = pos;
          throw new OverflowException("VLQ value exceeds 64-bit range.");
        }

        result = (result << 7) | (ulong) (b & 0x7F);
        if ((b & 0x80) == 0) {
          this.windowPos_ = pos;
          return result;
        }

        if (++byteCount >= 10) {
          this.windowPos_ = pos;
          throw new OverflowException("VLQ value exceeds 64-bit range.");
        }
      }

      this.windowPos_ = pos;
    }

    while (true) {
      var b = this.ReadByte();
      if (result > (ulong.MaxValue >> 7)) {
        throw new OverflowException("VLQ value exceeds 64-bit range.");
      }

      result = (result << 7) | (ulong) (b & 0x7F);
      if ((b & 0x80) == 0) {
        return result;
      }

      if (++byteCount >= 10) {
        throw new OverflowException("VLQ value exceeds 64-bit range.");
      }
    }
  }

  public ulong[] ReadVlqs(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<ulong>(checked((int) count));
    this.ReadVlqs(array);
    return array;
  }

  public void ReadVlqs(Span<ulong> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadVlq();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertZigZag32(int expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadZigZag32());

  public int ReadZigZag32() {
    var raw = this.ReadULeb128();
    if (raw > uint.MaxValue) {
      throw new OverflowException("ZigZag32 value exceeds 32-bit range.");
    }

    var u = (uint) raw;
    return unchecked((int) ((u >> 1) ^ (uint) -(int) (u & 1u)));
  }

  public int[] ReadZigZag32s(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<int>(checked((int) count));
    this.ReadZigZag32s(array);
    return array;
  }

  public void ReadZigZag32s(Span<int> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadZigZag32();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertZigZag64(long expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadZigZag64());

  public long ReadZigZag64() {
    var u = this.ReadULeb128();
    return unchecked((long) ((u >> 1) ^ (ulong) (-(long) (u & 1UL))));
  }

  public long[] ReadZigZag64s(long count) {
    this.AssertCanReadElements_(count, 1);
    var array = AllocateUninitializedArray_<long>(checked((int) count));
    this.ReadZigZag64s(array);
    return array;
  }

  public void ReadZigZag64s(Span<long> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadZigZag64();
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertDecimal(decimal expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadDecimal());

  public decimal ReadDecimal() {
    Span<int> bits = stackalloc int[4];
    this.ReadInt32s(bits);
#if NET5_0_OR_GREATER
    return new decimal(bits);
#else
    return new decimal(
        bits[0],
        bits[1],
        bits[2],
        (bits[3] & int.MinValue) != 0,
        (byte) ((bits[3] >> 16) & 0x7F));
#endif
  }

  public decimal[] ReadDecimals(long count) {
    this.AssertCanReadElements_(count, 16);
    var array = AllocateUninitializedArray_<decimal>(checked((int) count));
    this.ReadDecimals(array);
    return array;
  }

  public void ReadDecimals(Span<decimal> dst) {
    for (var i = 0; i < dst.Length; ++i) {
      dst[i] = this.ReadDecimal();
    }
  }

  public float ReadFixedPoint(
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType) {
    if (integerType is IntegerType.Int64 or IntegerType.UInt64 or IntegerType.SLeb128 or IntegerType.ZigZag64) {
      var raw64 = integerType switch {
          IntegerType.UInt64 => this.ReadUInt64(),
          IntegerType.SLeb128 => unchecked((ulong) this.ReadSLeb128()),
          IntegerType.ZigZag64 => unchecked((ulong) this.ReadZigZag64()),
          _ => unchecked((ulong) this.ReadInt64()),
      };
      return BitLogic.ConvertFixedPointToSingle(
          raw64, signBits, integerBits, fractionBits);
    }
    if (integerType is IntegerType.ULeb128 or IntegerType.Vlq) {
      var rawVar = integerType == IntegerType.ULeb128
          ? this.ReadULeb128()
          : this.ReadVlq();
      return BitLogic.ConvertFixedPointToSingle(
          rawVar, signBits, integerBits, fractionBits);
    }

    var raw32 = this.ReadFixedPointRaw32_(integerType);
    return BitLogic.ConvertFixedPointToSingle(
        raw32, signBits, integerBits, fractionBits);
  }

  public double ReadFixedPointDouble(
      byte signBits,
      byte integerBits,
      byte fractionBits,
      IntegerType integerType) {
    if (integerType is IntegerType.Int64 or IntegerType.UInt64 or IntegerType.SLeb128 or IntegerType.ZigZag64) {
      var raw64 = integerType switch {
          IntegerType.UInt64 => this.ReadUInt64(),
          IntegerType.SLeb128 => unchecked((ulong) this.ReadSLeb128()),
          IntegerType.ZigZag64 => unchecked((ulong) this.ReadZigZag64()),
          _ => unchecked((ulong) this.ReadInt64()),
      };
      return BitLogic.ConvertFixedPointToDouble(
          raw64, signBits, integerBits, fractionBits);
    }
    if (integerType is IntegerType.ULeb128 or IntegerType.Vlq) {
      var rawVar = integerType == IntegerType.ULeb128
          ? this.ReadULeb128()
          : this.ReadVlq();
      return BitLogic.ConvertFixedPointToDouble(
          rawVar, signBits, integerBits, fractionBits);
    }

    var raw32 = this.ReadFixedPointRaw32_(integerType);
    return BitLogic.ConvertFixedPointToDouble(
        raw32, signBits, integerBits, fractionBits);
  }

  private uint ReadFixedPointRaw32_(IntegerType integerType)
    => integerType switch {
        IntegerType.Byte => this.ReadByte(),
        IntegerType.SByte => unchecked((uint) this.ReadSByte()),
        IntegerType.Int16 => unchecked((uint) this.ReadInt16()),
        IntegerType.UInt16 => this.ReadUInt16(),
        IntegerType.Int24 => unchecked((uint) this.ReadInt24()),
        IntegerType.UInt24 => this.ReadUInt24(),
        IntegerType.Int32 => unchecked((uint) this.ReadInt32()),
        IntegerType.UInt32 => this.ReadUInt32(),
        IntegerType.ZigZag32 => unchecked((uint) this.ReadZigZag32()),
        _ => throw new ArgumentOutOfRangeException(nameof(integerType), integerType, null)
    };
}