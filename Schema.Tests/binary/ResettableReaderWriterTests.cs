using System;
using System.IO;
using System.Text;

using NUnit.Framework;

using schema.binary;
using schema.text.reader;

namespace schema.binary;

internal sealed class ResettableReaderWriterTests {
  private sealed class DummyShared {
    public int Value { get; init; }
  }

  private sealed class NonDisposableStreamWrapper(Stream inner) : Stream {
    public bool WasDisposed { get; private set; }
    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => inner.CanWrite;
    public override long Length => inner.Length;
    public override long Position {
      get => inner.Position;
      set => inner.Position = value;
    }
    public override void Flush() => inner.Flush();
    public override int Read(byte[] buffer, int offset, int count)
      => inner.Read(buffer, offset, count);
    public override long Seek(long offset, SeekOrigin origin)
      => inner.Seek(offset, origin);
    public override void SetLength(long value) => inner.SetLength(value);
    public override void Write(byte[] buffer, int offset, int count)
      => inner.Write(buffer, offset, count);
    protected override void Dispose(bool disposing) {
      this.WasDisposed = true;
      base.Dispose(disposing);
    }
  }

  [Test]
  public void TestSchemaBinaryWriterResetAndLazyContext() {
    using var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
    bw.WriteInt32(0x01020304);
    bw.Align(8, 0xCC);
    var first = bw.ToArray();
    CollectionAssert.AreEqual(
        new byte[] { 0x04, 0x03, 0x02, 0x01, 0xCC, 0xCC, 0xCC, 0xCC },
        first);

    // Reset with switched endianness + tracked scopes & pointers.
    bw.Reset(Endianness.BigEndian);
    bw.PushTrackedContainerScope(cascadeToChildren: true);
    bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, "Nested.Leaf");
    bw.MarkStartOfTrackedMember("Nested");
    bw.PushContainerScope();
    bw.MarkStartOfTrackedMember("Leaf");
    bw.WriteUInt32(0x11223344);
    bw.MarkEndOfTrackedMember();
    bw.PopContainerScope();
    bw.MarkEndOfTrackedMember();
    bw.PopContainerScope();

    var second = bw.ToArray();
    CollectionAssert.AreEqual(
        new byte[] { 0x00, 0x00, 0x00, 0x04, 0x11, 0x22, 0x33, 0x44 },
        second);

    // Reset after Dispose() works cleanly, and SharedObjectRegistry resets cleanly.
    var shared = new DummyShared { Value = 7 };
    bw.Reset(Endianness.LittleEndian);
    Assert.That(bw.TryBeginSharedWrite(shared, out var h1), Is.True);
    bw.BeginSharedWrite(h1);
    bw.WriteInt32(shared.Value);
    bw.EndSharedWrite(h1);
    bw.Dispose();

    bw.Reset(Endianness.LittleEndian);
    Assert.That(bw.TryBeginSharedWrite(shared, out var h2), Is.True);
    bw.BeginSharedWrite(h2);
    bw.WriteInt32(99);
    bw.EndSharedWrite(h2);
    var third = bw.ToArray();
    CollectionAssert.AreEqual(new byte[] { 99, 0, 0, 0 }, third);
  }

  [Test]
  public void TestSchemaBinaryReaderResetClearsStateAndReusesStreams() {
    var little = new byte[] { 0x01, 0x00, 0x00, 0x00 };
    var big = new byte[] { 0x00, 0x00, 0x00, 0x02 };

    using var br = new SchemaBinaryReader(little, Endianness.LittleEndian);
    br.PushProvided("stale");
    br.SetShared(0, new DummyShared { Value = 1 });
    Assert.That(br.ReadInt32(), Is.EqualTo(1));

    var ownedStream = new NonDisposableStreamWrapper(new MemoryStream(big));
    br.Reset(ownedStream, Endianness.BigEndian, leaveOpen: false);
    Assert.That(br.TryGetProvided<string>(out _), Is.False);
    Assert.That(br.TryGetShared<DummyShared>(0, out _), Is.False);
    Assert.That(br.ReadInt32(), Is.EqualTo(2));

    var leftOpenStream = new NonDisposableStreamWrapper(
        new MemoryStream(new byte[] { 0x0A, 0x0B, 0x0C, 0x0D }));
    br.Reset(leftOpenStream, Endianness.LittleEndian, leaveOpen: true);
    Assert.That(ownedStream.WasDisposed, Is.True);
    Assert.That(br.ReadByte(), Is.EqualTo(0x0A));

    // Switching away should update leftOpenStream position cleanly without disposing it.
    br.Reset(little.AsMemory(), Endianness.LittleEndian);
    Assert.That(leftOpenStream.WasDisposed, Is.False);
    Assert.That(leftOpenStream.Position, Is.EqualTo(1));
    Assert.That(br.ReadInt32(), Is.EqualTo(1));

    // Reset works even after Dispose().
    br.Dispose();
    br.Reset(big, Endianness.BigEndian);
    Assert.That(br.ReadInt32(), Is.EqualTo(2));
  }

  [Test]
  public void TestSchemaTextReaderResetAcrossStringsAndStreams() {
    using var tr = new SchemaTextReader("\thello\n\tworld", tabWidth: 4);
    Assert.That(tr.ReadChar(), Is.EqualTo('\t'));
    Assert.That(tr.IndexInLine, Is.EqualTo(4));
    tr.ReadUpToAndPastTerminator("\n");
    Assert.That(tr.LineNumber, Is.EqualTo(1));

    var utf8Bytes = Encoding.UTF8.GetBytes("  abc\n123");
    using var ms8 = new MemoryStream(utf8Bytes);
    tr.Reset(ms8, Encoding.UTF8, tabWidth: 2);
    Assert.That(tr.LineNumber, Is.EqualTo(0));
    Assert.That(tr.IndexInLine, Is.EqualTo(0));
    tr.SkipManyIfPresent(" ");
    Assert.That(tr.ReadWord(), Is.EqualTo("abc"));

    var utf16LeWithBom = Encoding.Unicode.GetPreamble();
    var payload16 = Encoding.Unicode.GetBytes("hi\tthere");
    var combined = new byte[utf16LeWithBom.Length + payload16.Length];
    Buffer.BlockCopy(utf16LeWithBom, 0, combined, 0, utf16LeWithBom.Length);
    Buffer.BlockCopy(payload16, 0, combined, utf16LeWithBom.Length, payload16.Length);
    using var ms16 = new MemoryStream(combined);
    tr.Reset(ms16, Encoding.UTF8, tabWidth: 8);
    Assert.That(tr.ReadWord(), Is.EqualTo("hi"));
    Assert.That(tr.ReadChar(), Is.EqualTo('\t'));
    Assert.That(tr.IndexInLine, Is.EqualTo(8));

    tr.Reset("final", tabWidth: 4);
    Assert.That(tr.ReadWord(), Is.EqualTo("final"));
  }
}

