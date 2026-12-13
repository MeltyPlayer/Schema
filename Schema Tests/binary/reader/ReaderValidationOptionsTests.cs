using System;
using System.IO;

using NUnit.Framework;


namespace schema.binary.reader;

internal class ReaderValidationOptionsTests {
  private sealed class NonSeekableMemoryStream(byte[] data) : Stream {
    private int pos_;

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position {
      get => throw new NotSupportedException();
      set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) {
      var remaining = data.Length - this.pos_;
      var toCopy = Math.Min(count, remaining);
      if (toCopy <= 0) {
        return 0;
      }

      Array.Copy(data, this.pos_, buffer, offset, toCopy);
      this.pos_ += toCopy;
      return toCopy;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
  }

  [Test]
  public void TestDefaultOptionsAllowArbitraryPaddingBytes() {
    byte[] bytes = [0x11, 0xDE, 0xAD, 0xBE, 0x22, 0xAA, 0x55, 0x33];

    using var br = new SchemaBinaryReader(bytes);
    Assert.IsFalse(br.ValidationOptions.ValidatePadding);
    Assert.AreEqual(0x11, br.ReadByte());
    br.Align(4, 0x00);
    Assert.AreEqual(0x22, br.ReadByte());
    br.SkipPadding(2, 0xFF);
    Assert.AreEqual(0x33, br.ReadByte());
  }

  [Test]
  public void TestStrictOptionsAcceptValidZeroAndCustomFillPadding() {
    byte[] bytes = [0x11, 0x00, 0x00, 0x00, 0x22, 0xAA, 0xAA, 0xAA, 0x33, 0xEE, 0xEE, 0x44];

    using var br = new SchemaBinaryReader(bytes, SchemaValidationOptions.Strict);
    Assert.IsTrue(br.ValidationOptions.ValidatePadding);
    Assert.AreEqual(0x11, br.ReadByte());
    br.Align(4);
    Assert.AreEqual(0x22, br.ReadByte());
    br.Align(4, 0xAA);
    Assert.AreEqual(0x33, br.ReadByte());
    br.SkipPadding(2, 0xEE);
    Assert.AreEqual(0x44, br.ReadByte());
  }

  [Test]
  public void TestStrictOptionsThrowOnInvalidAlignOrPaddingBytes() {
    byte[] badZeroAlign = [0x11, 0x00, 0x01, 0x00, 0x22];
    using (var br = new SchemaBinaryReader(badZeroAlign, SchemaValidationOptions.Strict)) {
      Assert.AreEqual(0x11, br.ReadByte());
      Assert.Throws(Is.InstanceOf<Exception>(), () => br.Align(4));
    }

    byte[] badCustomAlign = [0x11, 0xAA, 0xAB, 0xAA, 0x22];
    using (var br = new SchemaBinaryReader(badCustomAlign, SchemaValidationOptions.Strict)) {
      Assert.AreEqual(0x11, br.ReadByte());
      Assert.Throws(Is.InstanceOf<Exception>(), () => br.Align(4, 0xAA));
    }

    byte[] badSkipPad = [0x11, 0xDD, 0xDC, 0x22];
    using (var br = new SchemaBinaryReader(badSkipPad, SchemaValidationOptions.Strict)) {
      Assert.AreEqual(0x11, br.ReadByte());
      Assert.Throws(Is.InstanceOf<Exception>(), () => br.SkipPadding(2, 0xDD));
    }
  }

  [Test]
  public void TestStrictOptionsWorkOnNonSeekableStream() {
    byte[] valid = [0x11, 0xBB, 0xBB, 0x22];
    using (var br = new SchemaBinaryReader(
        new NonSeekableMemoryStream(valid),
        SchemaValidationOptions.Strict)) {
      Assert.AreEqual(0x11, br.ReadByte());
      br.SkipPadding(2, 0xBB);
      Assert.AreEqual(0x22, br.ReadByte());
    }

    byte[] invalid = [0x11, 0xBB, 0xBC, 0x22];
    using (var br = new SchemaBinaryReader(
        new NonSeekableMemoryStream(invalid),
        SchemaValidationOptions.Strict)) {
      Assert.AreEqual(0x11, br.ReadByte());
      Assert.Throws(Is.InstanceOf<Exception>(), () => br.SkipPadding(2, 0xBB));
    }
  }
}

