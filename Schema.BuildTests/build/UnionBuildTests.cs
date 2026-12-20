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
    [CharCount(4)]
    public string Magic { get; set; } = "INIT";

    [SwitchOn(nameof(Magic))]
    [SwitchCase("IMGE", typeof(ImageSection))]
    [SwitchCase("SOND", typeof(SoundSection))]
    public ISection Section { get; set; } = new ImageSection();
  }

  [BinarySchema]
  public sealed partial class TaggedEnvelope : IBinaryConvertible {
    public byte Tag { get; set; }

    [SwitchOn(nameof(Tag))]
    [SwitchCase(0, null)]
    [SwitchCase(1, typeof(ChildSection))]
    [SwitchCase(0x3b, typeof(FallbackSection))]
    [SwitchCase(0x3e, typeof(FallbackSection))]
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
    [SwitchCase(PayloadFormat.NONE, typeof(FallbackSection))]
    [SwitchCase(PayloadFormat.IMAGE, typeof(ImageSection))]
    [SwitchCase(PayloadFormat.SOUND, typeof(SoundSection))]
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

  [BinarySchema]
  public partial class BaseUnionPayload : IBinaryConvertible {
    public byte A { get; set; }
  }

  [BinarySchema]
  public partial class DerivedUnionPayload : BaseUnionPayload {
    public byte B { get; set; }
  }

  [BinarySchema]
  public partial class SameContainerUnion : IBinaryConvertible {
    [NullTerminated]
    public string Tag { get; set; } = "";

    [SwitchOn(nameof(Tag))]
    [SwitchCase("}", typeof(BaseUnionPayload))]
    [SwitchCase("+", typeof(DerivedUnionPayload))]
    public BaseUnionPayload Payload { get; set; } = null!;
  }

  [BinarySchema]
  public partial class ParentTagHost : IBinaryConvertible {
    [NullTerminated]
    public string Tag { get; set; } = "}";
    public ChildUnionChild Child { get; set; } = new();

    [BinarySchema]
    public partial class ChildUnionChild : IBinaryConvertible, IChildOf<ParentTagHost> {
      public ParentTagHost Parent { get; set; } = null!;

      [SwitchOn("Parent.Tag")]
      [SwitchCase("}", typeof(BaseUnionPayload))]
      [SwitchCase("+", typeof(DerivedUnionPayload))]
      public BaseUnionPayload Payload { get; set; } = null!;
    }
  }

  [Test]
  public void TestSwitchOnParentTagAndDerivedBeforeBaseOrder() {
    var host = new ParentTagHost {
        Tag = "+",
        Child = new ParentTagHost.ChildUnionChild {
            Payload = new DerivedUnionPayload { A = 1, B = 2 },
        },
    };

    var ms = new MemoryStream();
    var bw = new SchemaBinaryWriter();
    host.Write(bw);
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;

    var br = new SchemaBinaryReader(ms);
    var parsedHost = br.ReadNew<ParentTagHost>();
    Assert.That(parsedHost.Tag, Is.EqualTo("+"));
    Assert.That(parsedHost.Child.Payload, Is.TypeOf<DerivedUnionPayload>());
    var derived = (DerivedUnionPayload) parsedHost.Child.Payload;
    Assert.That(derived.A, Is.EqualTo(1));
    Assert.That(derived.B, Is.EqualTo(2));

    var same = new SameContainerUnion {
        Payload = new DerivedUnionPayload { A = 3, B = 4 },
    };
    var ms2 = new MemoryStream();
    var bw2 = new SchemaBinaryWriter();
    same.Write(bw2);
    bw2.CompleteAndCopyTo(ms2);
    ms2.Position = 0;

    var br2 = new SchemaBinaryReader(ms2);
    var parsedSame = br2.ReadNew<SameContainerUnion>();
    Assert.That(parsedSame.Tag, Is.EqualTo("+"));
    Assert.That(parsedSame.Payload, Is.TypeOf<DerivedUnionPayload>());
  }

  [BinarySchema]
  public sealed partial class DefaultFallbackPacket : IBinaryConvertible {
    public byte Kind { get; set; }

    [SwitchOn(nameof(Kind))]
    [SwitchCase(1, typeof(ImageSection))]
    [SwitchDefault(typeof(FallbackSection))]
    public ISection? Body { get; set; }
  }

  [BinarySchema]
  public sealed partial class DefaultNullPacket : IBinaryConvertible {
    public byte Kind { get; set; }

    [SwitchOn(nameof(Kind))]
    [SwitchCase(1, typeof(ImageSection))]
    [SwitchDefault(null)]
    public ISection? Body { get; set; }
  }

  [Test]
  public async Task TestSwitchDefaultFallbackAndNullRoundTrip() {
    var fallback = new DefaultFallbackPacket {
        Kind = 0x77,
        Body = new FallbackSection { Stub = 0x42 },
    };

    var bw = new SchemaBinaryWriter();
    fallback.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var parsedFallback = br.ReadNew<DefaultFallbackPacket>();
    Assert.AreEqual(0x77, parsedFallback.Kind);
    Assert.That(parsedFallback.Body, Is.TypeOf<FallbackSection>());
    Assert.AreEqual(0x42, ((FallbackSection) parsedFallback.Body!).Stub);

    var nullSrc = new DefaultNullPacket {
        Kind = 0x99,
        Body = null,
    };
    var bw2 = new SchemaBinaryWriter();
    nullSrc.Write(bw2);
    var bytes2 = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw2);

    using var br2 = new SchemaBinaryReader(new MemoryStream(bytes2));
    var parsedNull = br2.ReadNew<DefaultNullPacket>();
    Assert.AreEqual(0x99, parsedNull.Kind);
    Assert.IsNull(parsedNull.Body);

    await BinarySchemaAssert.WritesAndReadsIdentically(fallback);
    await BinarySchemaAssert.WritesAndReadsIdentically(nullSrc);
  }
}

