using System;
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

public class EndianBinaryBufferedStream : IEndiannessStack {
  private static readonly SpanElementReverser SPAN_ELEMENT_REVERSER_ = new();
  private static readonly NoopSpanElementReverser NOOP_SPAN_ELEMENT_REVERSER_ =
      new();

  private readonly EndiannessStackImpl endiannessImpl_;

  private bool isCurrentlyOppositeEndianness_;
  private ISpanElementReverser reverserImpl_;

  public EndianBinaryBufferedStream(Endianness? endianness) {
    this.endiannessImpl_ = new EndiannessStackImpl(endianness);
    this.UpdateSpanElementReverser_();
  }

  public ISeekableReadableStream BaseStream {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get;
    set;
  }

  public byte[] Buffer { get; private set; }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void FillBuffer(long count, int? optStride = null) {
    if (count < 0 || count > int.MaxValue) {
      throw new ArgumentOutOfRangeException(nameof(count));
    }

    if (this.Buffer == null || this.Buffer.Length < count) {
      this.Buffer = new byte[count];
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

    var sizeOf = sizeof(T);
    this.reverserImpl_.ReverseElements(bSpan, sizeOf);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void FillBuffer(Span<byte> buffer, int? optStride = null) {
    if (buffer.Length == 0) {
      return;
    }

    var stride = optStride ?? buffer.Length;
    this.BaseStream.ReadIntoBuffer(buffer);
    this.reverserImpl_.ReverseElements(buffer, stride);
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
    this.reverserImpl_.Reverse(bSpan);
#else
    Span<byte> bSpan = stackalloc byte[sizeof(T)];
    this.BaseStream.ReadIntoBuffer(bSpan);
    this.reverserImpl_.Reverse(bSpan);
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

  private void UpdateSpanElementReverser_() {
    var newOppositeEndiannessOfSystem =
        this.endiannessImpl_.IsOppositeEndiannessOfSystem;
    if (this.isCurrentlyOppositeEndianness_ ==
        newOppositeEndiannessOfSystem &&
        this.reverserImpl_ != null) {
      return;
    }

    this.isCurrentlyOppositeEndianness_ = newOppositeEndiannessOfSystem;
    this.reverserImpl_ = newOppositeEndiannessOfSystem
        ? SPAN_ELEMENT_REVERSER_
        : NOOP_SPAN_ELEMENT_REVERSER_;
  }
}