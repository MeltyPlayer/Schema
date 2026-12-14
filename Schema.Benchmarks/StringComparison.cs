using System;
using System.IO;

using BenchmarkDotNet.Attributes;


namespace benchmarks;

public class StringComparison {
  public const int w = 100;
  public const int n = 100;
  private readonly Stream stream_ = new MemoryStream(n);

  [IterationSetup]
  public void BeforeEach() {
    this.stream_.Position = 0;
  }

  [Benchmark]
  public void ReadCharsSeparately() {
    Span<char> c = stackalloc char[n];
    for (var iteration = 0; iteration < w; ++iteration) {
      this.stream_.Position = 0;

      for (var i = 0; i < n; i++) {
        c[i] = (char) this.stream_.ReadByte();
      }
    }
  }

  [Benchmark]
  public void ReadCharsViaByteBuffer() {
    Span<byte> buffer = stackalloc byte[n];
    Span<char> c = stackalloc char[n];
    for (var iteration = 0; iteration < w; ++iteration) {
      this.stream_.Position = 0;

      this.stream_.ReadExactly(buffer);

      for (var i = 0; i < n; i++) {
        c[i] = (char) buffer[i];
      }
    }
  }
}