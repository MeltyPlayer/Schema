using System;
using System.IO;
using System.Text;


namespace schema.text.reader;

public sealed partial class SchemaTextReader : ITextReader {
  private readonly BufferedTextSource impl_;

  public SchemaTextReader(string text, int tabWidth = 4)
      : this(CreateTextSource_(text, tabWidth), tabWidth) { }

  public SchemaTextReader(Stream baseStream, int tabWidth = 4)
      : this(baseStream, null, tabWidth) { }

  public SchemaTextReader(Stream baseStream,
                          Encoding? fallbackEncoding,
                          int tabWidth = 4)
      : this(CreateStreamSource_(baseStream, fallbackEncoding, tabWidth),
             tabWidth) { }

  private static BufferedTextSource CreateTextSource_(string text, int tabWidth) {
    ValidateTabWidth_(tabWidth);
    return new BufferedTextSource(text);
  }

  private static BufferedTextSource CreateStreamSource_(
      Stream baseStream,
      Encoding? fallbackEncoding,
      int tabWidth) {
    ValidateTabWidth_(tabWidth);
    return new BufferedTextSource(baseStream, fallbackEncoding);
  }

  private static void ValidateTabWidth_(int tabWidth) {
    if (tabWidth <= 0) {
      throw new ArgumentOutOfRangeException(
          nameof(tabWidth),
          tabWidth,
          "Tab width must be positive.");
    }
  }

  private SchemaTextReader(BufferedTextSource impl, int tabWidth = 4) {
    ValidateTabWidth_(tabWidth);
    this.impl_ = impl;
    this.TabWidth = tabWidth;
  }

  public void Reset(string text, int tabWidth = 4) {
    ValidateTabWidth_(tabWidth);
    this.TabWidth = tabWidth;
    this.cachedLinePos_ = -1;
    this.cachedLineNumber_ = 0;
    this.cachedIndexInLine_ = 0;
    this.impl_.Reset(text);
  }

  public void Reset(
      Stream baseStream,
      Encoding? fallbackEncoding = null,
      int tabWidth = 4) {
    ValidateTabWidth_(tabWidth);
    this.TabWidth = tabWidth;
    this.cachedLinePos_ = -1;
    this.cachedLineNumber_ = 0;
    this.cachedIndexInLine_ = 0;
    this.impl_.Reset(baseStream, fallbackEncoding);
  }

  public void Dispose() => this.ReleaseUnmanagedResources_();

  private void ReleaseUnmanagedResources_() => this.impl_.Dispose();

  public T ReadNew<T>() where T : ITextDeserializable, new() {
    var value = new T();
    value.Read(this);
    return value;
  }

  public bool TryReadNew<T>(out T? value)
      where T : ITextDeserializable, new() {
    T? valueInternal = default;
    bool success = false;

    this.AdvanceIfTrue(tr => {
                         try {
                           valueInternal = tr.ReadNew<T>();
                           success = true;
                           return true;
                         } catch {
                           return false;
                         }
                       });

    value = valueInternal;
    return success;
  }

  public void ReadNews<T>(out T[] array, int length)
      where T : ITextDeserializable, new()
    => array = this.ReadNews<T>(length);

  public T[] ReadNews<T>(int length)
      where T : ITextDeserializable, new() {
    var array = new T[length];
    for (var i = 0; i < length; ++i) {
      array[i] = this.ReadNew<T>();
    }

    return array;
  }
}