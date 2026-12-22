using NUnit.Framework;

using schema.binary.validators;

namespace schema.binary.attributes;

internal class ExtensionFeaturesTests {
  [Test]
  public void TestTransformAndScopedSizeGeneration() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System;
        using System.Buffers;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class XorTransform : IStreamTransform {
          public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded)
            => decoded.Write(encoded);
          public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
            => encoded.Write(decoded);
        }

        [BinarySchema]
        public partial class Packet : IBinaryConvertible {
          [ScopedSize(IntegerType.UInt32)]
          [StreamTransform(typeof(XorTransform))]
          public Payload Data { get; } = new();
        }

        [BinarySchema]
        public partial class Payload : IBinaryConvertible {
          public int Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Data.Size (4 B, U32)<br/>
        ///     - 0x04: Data (4 B, Payload)<br/>
        /// </remarks>
        public partial class Packet;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Packet {
          public void Read(IBinaryReader br) {
            {
              var subSize = br.ReadUInt32();
              var _scopedEnd = br.BeginScopedRead(subSize);
              try {
                br.BeginTransformRead(static (_raw, _out) => __schemaTransform_Data.Decode(_raw, _out));
                try {
                  this.Data.Read(br);
                }
                finally {
                  br.EndTransformRead();
                }
              }
              finally {
                br.EndScopedRead();
                br.Position = _scopedEnd;
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Packet {
          public void Write(IBinaryWriter bw) {
            {
              var _sizePatch_bw = bw.ReservePatch(IntegerType.UInt32);
              var _scopedStart_bw = bw.GetAbsolutePosition();
              {
                bw.BeginTransformWrite();
                var _txOk = false;
                try {
                  this.Data.Write(bw);
                  bw.EndTransformWrite(static (_raw, _out) => __schemaTransform_Data.Encode(_raw, _out));
                  _txOk = true;
                }
                finally {
                  if (!_txOk) {
                    bw.AbortTransformWrite();
                  }
                }
              }
              var _subSize_bw = bw.GetAbsolutePosition() - _scopedStart_bw;
              bw.ResolvePatch(_sizePatch_bw, _subSize_bw);
            }
          }
        }

        """);
  }

  [Test]
  public void TestInvalidTransformDiagnostic() {
    var diags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public abstract class AbstractTransform : IStreamTransform {
          public abstract void Decode(System.ReadOnlySpan<byte> encoded, System.Buffers.IBufferWriter<byte> decoded);
          public abstract void Encode(System.ReadOnlySpan<byte> decoded, System.Buffers.IBufferWriter<byte> encoded);
        }

        [BinarySchema]
        [StreamTransform(typeof(AbstractTransform))]
        public partial class BadPacket : IBinaryConvertible {
          public int Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        diags,
        ExtensionFeatureValidators.TRANSFORM_INVALID_TYPE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestBinaryConverterValidAndInvalid() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public readonly record struct CustomColor(byte R, byte G, byte B);

        public sealed class CustomColorConverter : IBinaryConverter<CustomColor> {
          public CustomColor Read(IBinaryReader br)
            => new(br.ReadByte(), br.ReadByte(), br.ReadByte());
          public void Write(IBinaryWriter bw, CustomColor value) {
            bw.WriteByte(value.R);
            bw.WriteByte(value.G);
            bw.WriteByte(value.B);
          }
        }

        [BinarySchema]
        public partial class Holder : IBinaryConvertible {
          [BinaryConverter(typeof(CustomColorConverter))]
          public CustomColor Color { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Color (variable, CustomColor)<br/>
        /// </remarks>
        public partial class Holder;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Holder {
          public void Read(IBinaryReader br) {
            this.Color = __schemaConverter_Color.Read(br);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Holder {
          public void Write(IBinaryWriter bw) {
            __schemaConverter_Color.Write(bw, this.Color);
          }
        }

        """);

    var badDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class WrongConverter : IBinaryConverter<int> {
          public int Read(IBinaryReader br) => br.ReadInt32();
          public void Write(IBinaryWriter bw, int value) => bw.WriteInt32(value);
        }

        [BinarySchema]
        public partial class BadHolder : IBinaryConvertible {
          [BinaryConverter(typeof(WrongConverter))]
          public short Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badDiags,
        ExtensionFeatureValidators.BINARY_CONVERTER_INVALID_TYPE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestChecksumGenerationAndDiagnostics() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SignedPacket : IBinaryConvertible {
          [WChecksum(nameof(ComputeCrc), nameof(Header), EndMember = nameof(Footer))]
          public uint Checksum { get; set; }

          public int Header { get; set; }
          public int Footer { get; set; }

          private static uint ComputeCrc(ReadOnlySpan<byte> bytes) {
            uint sum = 0;
            foreach (var b in bytes) sum += b;
            return sum;
          }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xC (12 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Checksum (4 B, U32)<br/>
        ///     - 0x04: Header (4 B, I32)<br/>
        ///     - 0x08: Footer (4 B, I32)<br/>
        /// </remarks>
        public partial class SignedPacket {
          public const int SCHEMA_SIZE = 0xC;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SignedPacket {
          public void Read(IBinaryReader br) {
            this.Checksum = br.ReadUInt32();
            this.Header = br.ReadInt32();
            this.Footer = br.ReadInt32();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SignedPacket {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Checksum");
              bw.WriteComputedFixupRelativeToScope(IntegerType.UInt32, "Header", 0, __SchemaChecksum_Checksum, "Footer", 0);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Header");
              bw.WriteInt32(this.Header);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Footer");
              bw.WriteInt32(this.Footer);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);

    var badDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadChecksum : IBinaryConvertible {
          [WChecksum("MissingMethod", "MissingField")]
          public uint Checksum { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badDiags,
        ExtensionFeatureValidators.WCHECKSUM_INVALID_METHOD_RULE.DiagnosticDescriptor,
        ExtensionFeatureValidators.WCHECKSUM_INVALID_TARGET_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestValidationAttributesDiagnostics() {
    var badRange = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadValidation : IBinaryConvertible {
          [ValidateRange(10, 5)]
          public int Inverted { get; set; }

          [Assert("MissingPredicate")]
          public int Flag { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badRange,
        ExtensionFeatureValidators.VALIDATE_RANGE_INVALID_RULE.DiagnosticDescriptor,
        ExtensionFeatureValidators.ASSERT_INVALID_METHOD_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestStructWithRangeAndAssertValidationGeneration() {
    var gen = BinarySchemaTestUtil.GenerateAll(
        """
        using System.Runtime.InteropServices;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Assert(nameof(AreOrdered))]
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public partial struct ValidatedVertex : IBinaryConvertible {
          [ValidateRange(0, 100)]
          public int Min { get; set; }

          [Assert(nameof(IsPositive))]
          public int Max { get; set; }

          private static bool IsPositive(int v) => v > 0;
          private bool AreOrdered() => this.Min <= this.Max;
        }
        """);

    Assert.That(gen.Reader, Does.Contain("Asserts.True(this.Min >= ((int)0) && this.Min <= ((int)100))"));
    Assert.That(gen.Reader, Does.Contain("Asserts.True(IsPositive(this.Max))"));
    Assert.That(gen.Reader, Does.Contain("Asserts.True(this.AreOrdered())"));
    Assert.That(gen.Writer, Does.Contain("Asserts.True(this.AreOrdered())"));
  }

  [Test]
  public void TestStatelessVsStatefulTransformAndConverterInstantiation() {
    var src =
        """
        using System;
        using System.Buffers;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.optc;

        public sealed class StatelessTx : IStreamTransform {
          public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded)
            => decoded.Write(encoded);
          public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
            => encoded.Write(decoded);
        }

        public readonly struct StructTx : IStreamTransform {
          public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded)
            => decoded.Write(encoded);
          public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
            => encoded.Write(decoded);
        }

        public class BaseStatefulTx : IStreamTransform {
          private int count_;
          public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded) {
            this.count_++;
            decoded.Write(encoded);
          }
          public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded) {
            this.count_++;
            encoded.Write(decoded);
          }
        }

        public sealed class DerivedStatefulTx : BaseStatefulTx;

        public sealed class StatelessConv : IBinaryConverter<int> {
          public int Read(IBinaryReader br) => br.ReadInt32();
          public void Write(IBinaryWriter bw, int value) => bw.WriteInt32(value);
        }

        public readonly struct StructConv : IBinaryConverter<int> {
          public int Read(IBinaryReader br) => br.ReadInt32();
          public void Write(IBinaryWriter bw, int value) => bw.WriteInt32(value);
        }

        public sealed class StatefulConv : IBinaryConverter<int> {
          private int calls_;
          public int Read(IBinaryReader br) {
            this.calls_++;
            return br.ReadInt32();
          }
          public void Write(IBinaryWriter bw, int value) {
            this.calls_++;
            bw.WriteInt32(value);
          }
        }

        [BinarySchema]
        public partial class AllKinds : IBinaryConvertible {
          [StreamTransform(typeof(StatelessTx))]
          public int StatelessTransformed { get; set; }

          [StreamTransform<StructTx>]
          public int StructTransformed { get; set; }

          [StreamTransform(typeof(DerivedStatefulTx))]
          public int StatefulTransformed { get; set; }

          [BinaryConverter<StatelessConv>]
          public int StatelessConverted { get; set; }

          [BinaryConverter(typeof(StructConv))]
          public int StructConverted { get; set; }

          [BinaryConverter<StatefulConv>]
          public int StatefulConverted { get; set; }
        }
        """;
    var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation.Clone().AddSyntaxTrees(syntaxTree);
    var result = Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver
        .Create(new BinarySchemaGenerator())
        .RunGenerators(compilation)
        .GetRunResult();
    Assert.IsEmpty(result.Diagnostics);

    var generated = System.Linq.Enumerable.Single(
                              result.GeneratedTrees,
                              t => t.FilePath.EndsWith("AllKinds_0.g.cs"))
                          .ToString();
    Assert.That(generated, Does.Contain("private static readonly StatelessTx __schemaTransform_StatelessTransformed = new();"));
    Assert.That(generated, Does.Contain("__schemaTransform_StatelessTransformed.Decode("));
    Assert.That(generated, Does.Contain("default(StructTx).Decode("));
    Assert.That(generated, Does.Contain("new DerivedStatefulTx().Decode("));

    Assert.That(generated, Does.Contain("private static readonly StatelessConv __schemaConverter_StatelessConverted = new();"));
    Assert.That(generated, Does.Contain("__schemaConverter_StatelessConverted.Read(br)"));
    Assert.That(generated, Does.Contain("default(StructConv).Read(br)"));
    Assert.That(generated, Does.Contain("new StatefulConv().Read(br)"));
  }

  [Test]
  public void TestSelectStreamTransformCodegenAndSingleEval() {
    var gen = BinarySchemaTestUtil.GenerateAll(
        """
        using System;
        using System.Buffers;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class PassXor : IStreamTransform {
          public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded)
            => decoded.Write(encoded);
          public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
            => encoded.Write(decoded);
        }

        [BinarySchema]
        public partial class Packet : IBinaryConvertible {
          public byte Mode { get; set; }

          [RScopedSize(IntegerType.UInt16)]
          [RUntilEof]
          [SelectStreamTransform(nameof(SelectTx))]
          public byte[] Payload { get; set; } = [];

          private IStreamTransform? SelectTx()
            => this.Mode == 1 ? new PassXor() : null;
        }
        """);

    Assert.That(gen.Reader, Does.Contain("var _tx = this.SelectTx();"));
    Assert.That(gen.Reader, Does.Contain("var _txActive = _tx != null;"));
    Assert.That(gen.Reader, Does.Contain("if (_txActive)"));
    Assert.That(gen.Reader, Does.Contain("br.BeginTransformRead((_raw, _out) => _tx!.Decode(_raw, _out));"));
    Assert.That(gen.Reader, Does.Contain("br.EndTransformRead();"));
    Assert.That(gen.Reader, Does.Not.Contain("BeginTransformRead(static"));

    Assert.That(gen.Writer, Does.Contain("var _tx = this.SelectTx();"));
    Assert.That(gen.Writer, Does.Contain("bw.BeginTransformWrite();"));
    Assert.That(gen.Writer, Does.Contain("bw.EndTransformWrite((_raw, _out) => _tx.Encode(_raw, _out));"));
    Assert.That(gen.Writer, Does.Contain("bw.AbortTransformWrite();"));
    Assert.That(gen.Writer, Does.Not.Contain("EndTransformWrite(static"));
  }

  [Test]
  public void TestSelectStreamTransformDiagnostics() {
    var badSigDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadSig : IBinaryConvertible {
          [SelectStreamTransform(nameof(Missing))]
          public int A { get; set; }

          [SelectStreamTransform(nameof(WrongParams))]
          public int B { get; set; }

          [SelectStreamTransform(nameof(WrongReturn))]
          public int C { get; set; }

          private IStreamTransform? WrongParams(int x) => null;
          private int WrongReturn() => 0;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badSigDiags,
        ExtensionFeatureValidators.TRANSFORM_SELECTOR_INVALID_RULE.DiagnosticDescriptor,
        ExtensionFeatureValidators.TRANSFORM_SELECTOR_INVALID_RULE.DiagnosticDescriptor,
        ExtensionFeatureValidators.TRANSFORM_SELECTOR_INVALID_RULE.DiagnosticDescriptor);

    var conflictDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System;
        using System.Buffers;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class DummyTx : IStreamTransform {
          public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded) {}
          public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded) {}
        }

        [BinarySchema]
        [StreamTransform<DummyTx>]
        [SelectStreamTransform(nameof(Pick))]
        public partial class Combined : IBinaryConvertible {
          public int X { get; set; }
          private static IStreamTransform? Pick() => null;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        conflictDiags,
        ExtensionFeatureValidators.CANNOT_COMBINE_STREAM_TRANSFORM_AND_SELECT_RULE.DiagnosticDescriptor);

    var readNewInstanceDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial record ReadNewRec(
            [property: SelectStreamTransform(nameof(Pick))] int Value) : IBinaryConvertible<ReadNewRec> {
          private IStreamTransform? Pick() => null;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        readNewInstanceDiags,
        ExtensionFeatureValidators.READ_NEW_REQUIRES_STATIC_METHOD_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDiConstructorDiagnosticsAcrossTransformsConvertersAndContainers() {
    var diags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System;
        using System.Buffers;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class AmbiguousTx : IStreamTransform {
          public AmbiguousTx([InjectFromContext] byte k) {}
          public AmbiguousTx([InjectFromContext] byte k, [InjectFromContext] int extra) {}
          public void Decode(ReadOnlySpan<byte> e, IBufferWriter<byte> d) {}
          public void Encode(ReadOnlySpan<byte> d, IBufferWriter<byte> e) {}
        }

        public sealed class MixedConv : IBinaryConverter<int> {
          public MixedConv([InjectFromContext] int a, int notInjected) {}
          public int Read(IBinaryReader br) => br.ReadInt32();
          public void Write(IBinaryWriter bw, int v) => bw.WriteInt32(v);
        }

        public sealed class MarkerTx : IStreamTransform {
          public MarkerTx([InjectFromContext] IBinarySerializable badMarker) {}
          public void Decode(ReadOnlySpan<byte> e, IBufferWriter<byte> d) {}
          public void Encode(ReadOnlySpan<byte> d, IBufferWriter<byte> e) {}
        }

        [BinarySchema]
        public partial class DiChild : IBinaryConvertible {
          public DiChild([InjectFromContext] byte key) {}
          public byte V { get; set; }
        }

        [BinarySchema]
        public partial class Host : IBinaryConvertible {
          [ProvideToContext]
          public byte Key { get; set; }

          [StreamTransform<AmbiguousTx>]
          public int A { get; set; }

          [BinaryConverter<MixedConv>]
          public int B { get; set; }

          [StreamTransform<MarkerTx>]
          public int C { get; set; }

          public DiChild ReadOnlyChild { get; } = null!;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        diags,
        ExtensionFeatureValidators.AMBIGUOUS_DI_CONSTRUCTOR_RULE.DiagnosticDescriptor,
        ExtensionFeatureValidators.DI_CONSTRUCTOR_UNANNOTATED_PARAMS_RULE.DiagnosticDescriptor,
        InjectValidator.INJECT_CANNOT_TARGET_MARKER_TYPE_RULE.DiagnosticDescriptor,
        ExtensionFeatureValidators.CHILD_DI_CTOR_REQUIRES_SETTABLE_MEMBER_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDiConstructorGraphOrderingAndMissingProvideDiagnostics() {
    var diags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System;
        using System.Buffers;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class KeyTx : IStreamTransform {
          public KeyTx([InjectFromContext] byte key) {}
          public void Decode(ReadOnlySpan<byte> e, IBufferWriter<byte> d) {}
          public void Encode(ReadOnlySpan<byte> d, IBufferWriter<byte> e) {}
        }

        public sealed class ScaleConv : IBinaryConverter<int> {
          public ScaleConv([InjectFromContext("Scale")] short scale) {}
          public int Read(IBinaryReader br) => br.ReadInt32();
          public void Write(IBinaryWriter bw, int v) => bw.WriteInt32(v);
        }

        [BinarySchema]
        public partial class BadOrderRoot : IBinaryConvertible {
          [StreamTransform<KeyTx>]
          public int Payload { get; set; }

          [ProvideToContext]
          public byte KeyAfter { get; set; }

          [BinaryConverter<ScaleConv>]
          public int MissingKeyed { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        diags,
        ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor,
        ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestPositionalRecordInjectFromContextAndStandaloneHelpersHaveNoOrphanWarning() {
    var src =
        """
        #nullable enable
        using System;
        using System.Buffers;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class HelperTx([InjectFromContext] byte key) : IStreamTransform {
          public void Decode(ReadOnlySpan<byte> e, IBufferWriter<byte> d) => d.Write(e);
          public void Encode(ReadOnlySpan<byte> d, IBufferWriter<byte> e) => e.Write(d);
        }

        public readonly struct HelperConv([InjectFromContext("Mul")] int mul) : IBinaryConverter<int> {
          public int Read(IBinaryReader br) => br.ReadInt32() * mul;
          public void Write(IBinaryWriter bw, int v) => bw.WriteInt32(v / mul);
        }

        [BinarySchema]
        public partial record ChildRecord(
            int Serialized,
            [InjectFromContext] byte Mode) : IBinaryConvertible<ChildRecord>;

        [BinarySchema]
        public partial class RootHost : IBinaryConvertible {
          [ProvideToContext]
          public byte Mode { get; set; }

          [ProvideToContext("Mul")]
          public int Mul { get; set; }

          [StreamTransform<HelperTx>]
          public ChildRecord Child { get; set; } = default!;

          [BinaryConverter<HelperConv>]
          public int Scaled { get; set; }
        }
        """;

    var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation.Clone().AddSyntaxTrees(syntaxTree);
    var result = Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver
        .Create(new BinarySchemaGenerator())
        .RunGenerators(compilation)
        .GetRunResult();
    Assert.IsEmpty(result.Diagnostics);

    var childTree = System.Linq.Enumerable.Single(
        result.GeneratedTrees,
        t => t.FilePath.EndsWith("ChildRecord_0.g.cs")).ToString();
    Assert.That(childTree, Does.Contain("_m_Serialized = br.ReadInt32();"));
    Assert.That(childTree, Does.Contain("_m_Mode = br.GetProvided<byte>();"));
    Assert.That(childTree, Does.Not.Contain("Mode = br.ReadByte()"));
    Assert.That(childTree, Does.Contain("bw.WriteInt32(this.Serialized);"));
    Assert.That(childTree, Does.Not.Contain("bw.WriteByte(this.Mode)"));
  }

  [Test]
  public void TestPreAllocatedReadOnlyCustomCtorChildDoesNotRequireReadNew() {
    var src = """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class CustomChild(int arg) : IBinaryDeserializable {
          [Ignore]
          public int Arg { get; } = arg;
          public byte Value { get; set; }
        }

        [BinarySchema]
        public sealed partial class HostWrapper(int arg) : IBinaryDeserializable {
          private readonly CustomChild impl_ = new(arg);
        }
        """;

    schema.binary.validators.ValidatorManager.EnsureInitialized();
    var host = BinarySchemaTestUtil.ParseAll(src)[1];
    Assert.IsEmpty(host.Diagnostics);
    var readerCode = new schema.binary.codegen.BinarySchemaReaderGenerator().Generate(host);
    Assert.That(readerCode, Does.Contain("this.impl_.Read(br);"));
    Assert.That(readerCode, Does.Not.Contain("ReadNew"));
  }

  [Test]
  public void TestBinaryConverterSkipsRequiredStringBoolAndSequenceValidators() {
    var src = """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class CustomStringConverter : IBinaryConverter<string> {
          public string Read(IBinaryReader br) => br.ReadString(br.ReadByte());
          public void Write(IBinaryWriter bw, string value) {
            bw.WriteByte((byte)value.Length);
            bw.WriteString(value);
          }
        }

        public sealed class CustomBoolConverter : IBinaryConverter<bool> {
          public bool Read(IBinaryReader br) => br.ReadByte() != 0;
          public void Write(IBinaryWriter bw, bool value) => bw.WriteByte((byte)(value ? 1 : 0));
        }

        public sealed class CustomArrayConverter : IBinaryConverter<int[]> {
          public int[] Read(IBinaryReader br) => [br.ReadInt32()];
          public void Write(IBinaryWriter bw, int[] value) => bw.WriteInt32(value[0]);
        }

        [BinarySchema]
        public sealed partial class ConvertedHost : IBinaryConvertible {
          [BinaryConverter<CustomStringConverter>]
          public string Text { get; set; }

          [BinaryConverter<CustomBoolConverter>]
          public bool Flag { get; set; }

          [BinaryConverter<CustomArrayConverter>]
          public int[] Values { get; set; }
        }
        """;

    var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation.Clone().AddSyntaxTrees(syntaxTree);
    var result = Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver
        .Create(new BinarySchemaGenerator())
        .RunGenerators(compilation)
        .GetRunResult();
    Assert.IsEmpty(result.Diagnostics);

    var hostTree = System.Linq.Enumerable.Single(
        result.GeneratedTrees,
        t => t.FilePath.EndsWith("ConvertedHost_0.g.cs")).ToString();
    Assert.That(hostTree, Does.Contain("__schemaConverter_Text.Read(br);"));
    Assert.That(hostTree, Does.Contain("__schemaConverter_Flag.Read(br);"));
    Assert.That(hostTree, Does.Contain("__schemaConverter_Values.Read(br);"));
  }
}

