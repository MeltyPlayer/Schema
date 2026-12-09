using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class UnionBuildTests {
  public interface ISection : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class ImageSection : ISection {
    public ushort Width { get; set; }
    public ushort Height { get; set; }
  }

  [BinarySchema]
  public sealed partial class SoundSection : ISection {
    public uint SampleRate { get; set; }
  }

  [BinarySchema]
  public sealed partial class FallbackSection : ISection {
    public byte Stub { get; set; }
  }

  [BinarySchema]
  public sealed partial class ChildSection : ISection, IChildOf<TaggedEnvelope> {
    public TaggedEnvelope Parent { get; set; } = null!;
    public byte LocalFlag { get; set; }
  }

  [BinarySchema]
  public sealed partial class SectionPacket : IBinaryConvertible {
    [StringLengthSource(4)]
    public string Magic { get; set; } = "INIT";

    [SwitchOn(nameof(Magic))]
    [UnionCase("IMGE", typeof(ImageSection))]
    [UnionCase("SOND", typeof(SoundSection))]
    public ISection Section { get; set; } = new ImageSection();
  }

  [BinarySchema]
  public sealed partial class TaggedEnvelope : IBinaryConvertible {
    public byte Tag { get; set; }

    [SwitchOn(nameof(Tag))]
    [UnionCase(0, null)]
    [UnionCase(1, typeof(ChildSection))]
    [UnionCase(0x3b, typeof(FallbackSection))]
    [UnionCase(0x3e, typeof(FallbackSection))]
    public ISection? Payload { get; set; }
  }

  public enum PayloadFormat : byte {
    NONE = 0,
    IMAGE = 1,
    SOUND = 2,
  }

  [BinarySchema]
  public sealed partial class NestedTagHeader : IBinaryConvertible {
    public PayloadFormat Format { get; set; }
  }

  [BinarySchema]
  public sealed partial class NestedTagEnvelope : IBinaryConvertible {
    public NestedTagHeader Header { get; } = new();

    [SwitchOn(nameof(Header) + "." + nameof(NestedTagHeader.Format))]
    [UnionCase(PayloadFormat.IMAGE, typeof(ImageSection))]
    [UnionCase(PayloadFormat.SOUND, typeof(SoundSection))]
    public ISection Body { get; set; } = new SoundSection();
  }

  [Test]
  public async Task TestStringTaggedUnionAutoSyncsTagOnWriteAndRoundTrips() {
    var src = new SectionPacket {
        Magic = "STAL", // intentionally stale; Write must overwrite with "SOND"
        Section = new SoundSection { SampleRate = 48000 },
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    Assert.AreEqual(8, bytes.Length);
    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var dst = br.ReadNew<SectionPacket>();

    Assert.AreEqual("SOND", dst.Magic);
    Assert.IsInstanceOf<SoundSection>(dst.Section);
    Assert.AreEqual(48000u, ((SoundSection) dst.Section).SampleRate);
  }

  [Test]
  public async Task TestUnionWithNullCaseChildAndMultiTagFallback() {
    var childEnvelope = new TaggedEnvelope {
        Payload = new ChildSection { LocalFlag = 0x5A },
    };
    var bw1 = new SchemaBinaryWriter();
    childEnvelope.Write(bw1);
    using (var br1 = new SchemaBinaryReader(
               new MemoryStream(
                   await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw1)))) {
      var read1 = br1.ReadNew<TaggedEnvelope>();
      Assert.AreEqual(1, read1.Tag);
      var child = (ChildSection) read1.Payload!;
      Assert.AreSame(read1, child.Parent);
      Assert.AreEqual(0x5A, child.LocalFlag);
    }

    var nullEnvelope = new TaggedEnvelope { Tag = 99, Payload = null };
    var bw2 = new SchemaBinaryWriter();
    nullEnvelope.Write(bw2);
    var bytes2 = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw2);
    Assert.AreEqual(1, bytes2.Length);
    using (var br2 = new SchemaBinaryReader(new MemoryStream(bytes2))) {
      var read2 = br2.ReadNew<TaggedEnvelope>();
      Assert.AreEqual(0, read2.Tag);
      Assert.IsNull(read2.Payload);
    }

    var multiTagEnvelope = new TaggedEnvelope {
        Tag = 0x3e,
        Payload = new FallbackSection { Stub = 0x12 },
    };
    var bw3 = new SchemaBinaryWriter();
    multiTagEnvelope.Write(bw3);
    using (var br3 = new SchemaBinaryReader(
               new MemoryStream(
                   await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw3)))) {
      var read3 = br3.ReadNew<TaggedEnvelope>();
      Assert.AreEqual(0x3e, read3.Tag);
      Assert.AreEqual(0x12, ((FallbackSection) read3.Payload!).Stub);
    }
  }

  [Test]
  public async Task TestNestedHeaderEnumSwitchOnRoundTrips() {
    var src = new NestedTagEnvelope {
        Body = new ImageSection { Width = 640, Height = 480 },
    };

    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    using var br = new SchemaBinaryReader(
        new MemoryStream(
            await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw)));
    var dst = br.ReadNew<NestedTagEnvelope>();

    Assert.AreEqual(PayloadFormat.IMAGE, dst.Header.Format);
    var image = (ImageSection) dst.Body;
    Assert.AreEqual(640, image.Width);
    Assert.AreEqual(480, image.Height);
  }
}

