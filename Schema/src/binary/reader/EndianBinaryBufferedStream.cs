using System;
using System.Buffers;
#if NET8_0_OR_GREATER
using System.Buffers.Binary;
#endif
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;

using schema.util;
using schema.util.streams;


namespace schema.binary;

public interface ISpanElementReverser {
  void Reverse(Span<byte> span);
  void ReverseElements(Span<byte> span, int stride);
}

public class SpanElementReverser : ISpanElementReverser {
  public void Reverse(Span<byte> span) => span.Reverse();

  public void ReverseElements(Span<byte> bytes, int stride)
    => ReverseElementsStatic(bytes, stride);

  internal static void ReverseElementsStatic(Span<byte> bytes, int stride) {
    if (stride <= 0 || (bytes.Length % stride) != 0) {
      throw new ArgumentOutOfRangeException(nameof(stride));
    }
    if (stride == 1) {
      return;
    }
#if NET8_0_OR_GREATER
    if (stride == 2) {
      var shorts = bytes.Cast<byte, short>();
      BinaryPrimitives.ReverseEndianness(shorts, shorts);
      return;
    }

    if (stride == 4) {
      var ints = bytes.Cast<byte, int>();
      BinaryPrimitives.ReverseEndianness(ints, ints);
      return;
    }

    if (stride == 8) {
      var longs = bytes.Cast<byte, long>();
      BinaryPrimitives.ReverseEndianness(longs, longs);
      return;
    }
#else
    if (stride == 2) {
      var shorts = bytes.Cast<byte, ushort>();
      for (var i = 0; i < shorts.Length; ++i) {
        var v = shorts[i];
        shorts[i] = (ushort) ((v >> 8) | (v << 8));
      }

      return;
    }

    if (stride == 4) {
      var ints = bytes.Cast<byte, uint>();
      for (var i = 0; i < ints.Length; ++i) {
        ints[i] = ReverseUInt32_(ints[i]);
      }

      return;
    }

    if (stride == 8) {
      var longs = bytes.Cast<byte, ulong>();
      for (var i = 0; i < longs.Length; ++i) {
        var v = longs[i];
        longs[i] = ((ulong) ReverseUInt32_((uint) v) << 32) |
                   ReverseUInt32_((uint) (v >> 32));
      }

      return;
    }
#endif

    for (var i = 0; i < bytes.Length; i += stride) {
      bytes.Slice(i, stride).Reverse();
    }
  }

#if !NET8_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static uint ReverseUInt32_(uint v)
    => ((v & 0x000000FFu) << 24) |
       ((v & 0x0000FF00u) << 8) |
       ((v & 0x00FF0000u) >> 8) |
       ((v & 0xFF000000u) >> 24);
#endif
}

public class NoopSpanElementReverser : ISpanElementReverser {
  public void Reverse(Span<byte> span) { }
  public void ReverseElements(Span<byte> span, int stride) { }
}

public class EndianBinaryBufferedStream : IEndiannessStack, IDisposable {
  private EndiannessStackCore endiannessImpl_;

  private bool isCurrentlyOppositeEndianness_;
  private bool ownsPooledBuffer_;

  public EndianBinaryBufferedStream(Endianness? endianness) {
    this.endiannessImpl_.Init(endianness);
    this.Buffer = Array.Empty<byte>();
    this.UpdateSpanElementReverser_();
  }

  public ISeekableReadableStream BaseStream {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get;
    set;
  }

  public byte[] Buffer { get; private set; }

  public void Dispose() {
    if (this.ownsPooledBuffer_ && this.Buffer.Length > 0) {
      var buf = this.Buffer;
      this.Buffer = Array.Empty<byte>();
      this.ownsPooledBuffer_ = false;
      ArrayPool<byte>.Shared.Return(buf);
    }
    GC.SuppressFinalize(this);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void FillBuffer(long count, int? optStride = null) {
    if (count < 0 || count > int.MaxValue) {
      throw new ArgumentOutOfRangeException(nameof(count));
    }

    if (this.Buffer == null || this.Buffer.Length < count) {
      if (this.ownsPooledBuffer_ && this.Buffer != null && this.Buffer.Length > 0) {
        ArrayPool<byte>.Shared.Return(this.Buffer);
      }

      this.Buffer = count == 0
          ? Array.Empty<byte>()
          : ArrayPool<byte>.Shared.Rent((int) count);
      this.ownsPooledBuffer_ = count > 0;
    }

    FillBuffer(new Span<byte>(this.Buffer, 0, (int) count), optStride);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void FillBuffer<T>(Span<T> buffer) where T : unmanaged {
    if (buffer.Length == 0) {
      return;
    }

    this.BaseStream.ReadIntoBuffer(buffer.AsBytes());
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public unsafe void FillBufferAndReverse<T>(Span<T> buffer)
      where T : unmanaged {
    if (buffer.Length == 0) {
      return;
    }

    var bSpan = buffer.AsBytes();
    this.BaseStream.ReadIntoBuffer(bSpan);

    if (this.isCurrentlyOppositeEndianness_) {
      SpanElementReverser.ReverseElementsStatic(bSpan, sizeof(T));
    }
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void FillBuffer(Span<byte> buffer, int? optStride = null) {
    if (buffer.Length == 0) {
      return;
    }

    var stride = optStride ?? buffer.Length;
    this.BaseStream.ReadIntoBuffer(buffer);
    if (this.isCurrentlyOppositeEndianness_) {
      SpanElementReverser.ReverseElementsStatic(buffer, stride);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public byte ReadByte() {
    return this.BaseStream.ReadByte();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T Read<T>() where T : unmanaged {
    this.Read(out T val);
    return val;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public unsafe void Read<T>(out T val) where T : unmanaged {
#if NETCOREAPP2_1_OR_GREATER || NETSTANDARD2_1_OR_GREATER
    val = default;
    var bSpan = UnsafeUtil.AsSpan(ref val).AsBytes();
    this.BaseStream.ReadIntoBuffer(bSpan);
    if (this.isCurrentlyOppositeEndianness_) {
      bSpan.Reverse();
    }
#else
    Span<byte> bSpan = stackalloc byte[sizeof(T)];
    this.BaseStream.ReadIntoBuffer(bSpan);
    if (this.isCurrentlyOppositeEndianness_) {
      bSpan.Reverse();
    }
    fixed (byte* ptr = bSpan) {
      val = Unsafe.ReadUnaligned<T>(ptr);
    }
#endif
  }


  public Endianness Endianness {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.endiannessImpl_.Endianness;
  }

  public bool IsOppositeEndiannessOfSystem {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.endiannessImpl_.IsOppositeEndiannessOfSystem;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushContainerEndianness(Endianness endianness) {
    this.endiannessImpl_.PushContainerEndianness(endianness);
    this.UpdateSpanElementReverser_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushMemberEndianness(Endianness endianness) {
    this.endiannessImpl_.PushMemberEndianness(endianness);
    this.UpdateSpanElementReverser_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopEndianness() {
    this.endiannessImpl_.PopEndianness();
    this.UpdateSpanElementReverser_();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private void UpdateSpanElementReverser_()
    => this.isCurrentlyOppositeEndianness_ =
        this.endiannessImpl_.IsOppositeEndiannessOfSystem;
}