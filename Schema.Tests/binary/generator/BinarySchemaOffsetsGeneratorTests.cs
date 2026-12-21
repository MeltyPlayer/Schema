using NUnit.Framework;


using schema.binary.codegen;

namespace schema.binary.generator;

internal class BinarySchemaOffsetsGeneratorTests {
  [Test]
  public void TestFullMetadataAlignPadOutOfLineAndControlAnnotations() {
    var src = """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [ProvideToContext]
        public sealed class RichContext { }

        [BinarySchema]
        [BigEndian]
        [BasePositionScope]
        [Magic("SPEC")]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class RichHeader : IBinaryConvertible {
          [Ignore]
          [ProvideToContext]
          public RichContext Context { get; } = new();

          [PadStart(2, FillByte = 0xAA)]
          [LittleEndian]
          [WPointerTo(nameof(Name))]
          public uint NamePtr { get; private set; }

          [WSizeOfMember(nameof(Body))]
          public ushort BodySize { get; private set; }

          [AlignEnd(8)]
          public byte Flags { get; set; }

          public RichBody Body { get; } = new();

          [RAtPointer(nameof(NamePtr))]
          [WDeferTo("Strings")]
          [NullTerminated]
          public string Name { get; set; } = "";
        }

        [BinarySchema]
        public sealed partial class RichBody : IChildOf<RichHeader>, IBinaryConvertible {
          public RichHeader Parent { get; set; }

          [InjectFromContext]
          public RichContext Context { get; set; }

          [FixedPoint(1, 7, 8)]
          public float Weight { get; set; }
        }
        """;

    var structures = BinarySchemaTestUtil.ParseAll(src);
    var gen = new BinarySchemaOffsetsGenerator();

    var headerOffsets = gen.Generate(structures[0]).ReplaceLineEndings();
    var expectedHeader = """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x10 / 16 bytes)<br/>
        ///   Endianness: BigEndian<br/>
        ///   BasePositionScope<br/>
        ///   Provides: Context<br/>
        ///   Emits queues: &quot;Strings&quot;<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Magic(&quot;SPEC&quot;) (4 B, ASCII)<br/>
        ///     - 0x04: [Pad] (2 B, fill 0xAA)<br/>
        ///     - 0x06: NamePtr (4 B, U32, [LE], pointer -&gt; Name)<br/>
        ///     - 0x0A: BodySize (2 B, U16, size -&gt; Body)<br/>
        ///     - 0x0C: Flags (1 B, U8)<br/>
        ///     - 0x0D: Align(8) (+3 B)<br/>
        ///     - 0x10: Body (variable, RichBody, child)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Name: @NamePtr (variable, ASCII, null-terminated, deferred -&gt; &quot;Strings&quot;)<br/>
        /// </remarks>
        public partial class RichHeader;

        """.ReplaceLineEndings();
    Assert.AreEqual(expectedHeader, headerOffsets);

    var bodyOffsets = gen.Generate(structures[1]).ReplaceLineEndings();
    var expectedBody = """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x2 (2 bytes)<br/>
        ///   Child of: RichHeader<br/>
        ///   Injects: RichContext Context<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Weight (2 B, Q1.7.8)<br/>
        /// </remarks>
        public partial class RichBody {
          public const int SCHEMA_SIZE = 0x2;
        }

        """.ReplaceLineEndings();
    Assert.AreEqual(expectedBody, bodyOffsets);
  }
}
