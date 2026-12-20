using System;
using System.Buffers;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

using CommunityToolkit.HighPerformance;

using schema.util.asserts;


namespace schema.util.streams;

public sealed class UnbufferedStreamReader : IDisposable {
  private readonly Stream impl_;
  private readonly Decoder decoder_;
  private readonly long baseOffset_ = 0;
  private char? pendingSurrogateLow_;

  private const int MAX_STACKALLOC_BYTE_COUNT_ = 256;

  public Encoding Encoding { get; }

  public UnbufferedStreamReader(Stream impl, Encoding? fallbackEncoding) {
    if (impl == null) {
      throw new ArgumentNullException(nameof(impl));
    }
    if (!impl.CanRead || !impl.CanSeek) {
      throw new ArgumentException(
          "Stream must be readable and seekable.",
          nameof(impl));
    }

    this.impl_ = impl;

    this.Encoding = GetEncoding_(impl, fallbackEncoding);
    this.baseOffset_ = impl.Position;

    this.decoder_ = this.Encoding.GetDecoder();
  }

  private static Encoding GetEncoding_(
      Stream stream,
      Encoding? fallbackEncoding = null) {
    long originalPosition = stream.Position;
    Span<byte> bom = stackalloc byte[4];
    int bytesRead = 0;
    while (bytesRead < 4) {
      int n = stream.Read(bom.Slice(bytesRead));
      if (n == 0) {
        break;
      }
      bytesRead += n;
    }

    if (bytesRead >= 4) {
      if (bom[0] == 0x00 &&
          bom[1] == 0x00 &&
          bom[2] == 0xFE &&
          bom[3] == 0xFF) {
        stream.Position = originalPosition + 4;
        return new UTF32Encoding(bigEndian: true, byteOrderMark: true);
      }

      if (bom[0] == 0xFF &&
          bom[1] == 0xFE &&
          bom[2] == 0x00 &&
          bom[3] == 0x00) {
        stream.Position = originalPosition + 4;
        return Encoding.UTF32;
      }
    }

    if (bytesRead >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF) {
      stream.Position = originalPosition + 3;
      return Encoding.UTF8;
    }

    if (bytesRead >= 2) {
      if (bom[0] == 0xFE && bom[1] == 0xFF) {
        stream.Position = originalPosition + 2;
        return Encoding.BigEndianUnicode;
      }

      if (bom[0] == 0xFF && bom[1] == 0xFE) {
        stream.Position = originalPosition + 2;
        return Encoding.Unicode;
      }
    }

    stream.Position = originalPosition;
    return fallbackEncoding ??
           new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
  }

  public void Dispose() => this.impl_.Dispose();

  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Position - this.baseOffset_;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set {
      this.pendingSurrogateLow_ = null;
      this.impl_.Position = this.baseOffset_ + value;
    }
  }

  public long Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.impl_.Length - this.baseOffset_;
  }

  public bool Eof {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.pendingSurrogateLow_ == null && this.Position >= this.Length;
  }

  public int MaxRemainingChars {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get {
      var remainingBytes = Math.Max(0, this.Length - this.Position);
      var clampedBytes = (int) Math.Min(remainingBytes, int.MaxValue / 4);
      return (this.pendingSurrogateLow_ != null ? 1 : 0) +
             this.Encoding.GetMaxCharCount(clampedBytes);
    }
  }

  public char ReadChar() {
    Asserts.Equal(true, this.TryReadChar(out var c));
    return c;
  }

  public unsafe bool TryReadChar(out char c) {
    if (this.pendingSurrogateLow_ is { } pendingLow) {
      c = pendingLow;
      this.pendingSurrogateLow_ = null;
      return true;
    }

    if (this.Encoding.IsSingleByte) {
      var raw = this.impl_.ReadByte();
      if (raw < 0) {
        c = default;
        return false;
      }
      byte b = (byte) raw;
      Span<char> oneChar = stackalloc char[1];
      this.Encoding.GetChars(new ReadOnlySpan<byte>(&b, 1), oneChar);
      c = oneChar[0];
      return true;
    }

    fixed (char* ptr = &c) {
      return this.ReadChars(new Span<char>(ptr, 1)) == 1;
    }
  }

  public unsafe int ReadChars(Span<char> dst) {
    if (dst.Length == 0) {
      return 0;
    }

    if (this.Encoding.IsSingleByte) {
      var remaining = this.Length - this.Position;
      if (remaining <= 0) {
        return 0;
      }

      var toRead = (int) Math.Min(dst.Length, remaining);
      byte[]? singleRented = null;
      Span<byte> singleBuf = toRead <= MAX_STACKALLOC_BYTE_COUNT_
          ? stackalloc byte[toRead]
          : (singleRented = ArrayPool<byte>.Shared.Rent(toRead)).AsSpan(0, toRead);
      try {
        var bytesRead = 0;
        while (bytesRead < singleBuf.Length) {
          var n = this.impl_.Read(singleBuf.Slice(bytesRead));
          if (n == 0) {
            break;
          }
          bytesRead += n;
        }
        return bytesRead == 0
            ? 0
            : this.Encoding.GetChars(singleBuf.Slice(0, bytesRead), dst);
      } finally {
        if (singleRented != null) {
          ArrayPool<byte>.Shared.Return(singleRented);
        }
      }
    }

    var totalCharsRead = 0;
    if (this.pendingSurrogateLow_ is { } pendingLow) {
      dst[totalCharsRead++] = pendingLow;
      this.pendingSurrogateLow_ = null;
      if (totalCharsRead == dst.Length) {
        return totalCharsRead;
      }
    }

    var basePosition = this.Position;
    var remainingBytes = this.Length - basePosition;
    if (remainingBytes <= 0) {
      return totalCharsRead;
    }

    this.decoder_.Reset();

    var remainingDst = dst.Length - totalCharsRead;
    var maxPerChar = Math.Max(1, this.Encoding.GetMaxByteCount(1));
    var safeCharCount = Math.Max(
        1,
        Math.Min(remainingDst, (int.MaxValue / maxPerChar) - 1));
    var maxByteCount = (int) Math.Min(
        remainingBytes,
        this.Encoding.GetMaxByteCount(safeCharCount));

    byte[]? rented = null;
    Span<byte> buffer = maxByteCount <= MAX_STACKALLOC_BYTE_COUNT_
        ? stackalloc byte[maxByteCount]
        : (rented = ArrayPool<byte>.Shared.Rent(maxByteCount)).AsSpan(
            0,
            maxByteCount);
    try {
      var bytesRead = 0;
      while (bytesRead < buffer.Length) {
        var n = this.impl_.Read(buffer.Slice(bytesRead));
        if (n == 0) {
          break;
        }
        bytesRead += n;
      }
      if (bytesRead == 0) {
        return totalCharsRead;
      }

      var atStreamEof = bytesRead == remainingBytes;
      Span<char> scalar = stackalloc char[2];
      fixed (byte* bufferPtr = buffer)
      fixed (char* scalarPtr = scalar) {
        var totalBytesUsed = 0;

        // Feed 1 byte at a time so Decoder.Convert never over-consumes 
        // past the exact byte boundary of dst.Length characters.
        while (totalCharsRead < dst.Length && totalBytesUsed < bytesRead) {
          this.decoder_.Convert(
              bufferPtr + totalBytesUsed,
              1,
              scalarPtr,
              scalar.Length,
              flush: atStreamEof && totalBytesUsed == bytesRead - 1,
              out var bytesUsed,
              out var charsUsed,
              out _);

          totalBytesUsed += bytesUsed;
          if (charsUsed > 0) {
            var remainingCapacity = dst.Length - totalCharsRead;
            var toCopy = Math.Min(charsUsed, remainingCapacity);
            for (var c = 0; c < toCopy; ++c) {
              dst[totalCharsRead++] = scalar[c];
            }

            if (charsUsed > toCopy) {
              this.pendingSurrogateLow_ = scalar[toCopy];
            }
          }
        }

        this.impl_.Position = this.baseOffset_ + basePosition + totalBytesUsed;
        return totalCharsRead;
      }
    } finally {
      if (rented != null) {
        ArrayPool<byte>.Shared.Return(rented);
      }
    }
  }
}