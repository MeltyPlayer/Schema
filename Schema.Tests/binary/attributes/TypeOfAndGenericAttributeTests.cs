using System;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

using schema.binary.bitfield;
using schema.binary.validators;


namespace schema.binary.attributes;

internal class TypeOfAndGenericAttributeTests {
  [Test]
  public void TestTypeOfWireAttributesCodegen() {
    BinarySchemaTestUtil.AssertReaderGenerated(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class TypeOfWrapper : IBinaryConvertible {
          [IntegerFormat(typeof(ushort))]
          public int IntField { get; set; }

          [NumberFormat(typeof(Half))]
          public float FloatField { get; set; }

          [IntegerFormat(typeof(byte))]
          public bool BoolField { get; set; }

          [If(typeof(byte))]
          public int? OptField { get; set; }

          [CharCount(typeof(byte))]
          public string Text { get; set; } = "";

          [ElementCount(typeof(ushort))]
          public uint[] Items { get; set; }

          [SequenceByteCount(typeof(byte))]
          public ushort[] ByteLenItems { get; set; }

          [ScopedSize(typeof(ushort))]
          public ChildItem ScopedChild { get; set; }

          [ElementCount((uint) 2)]
          [PointersToElements(typeof(uint))]
          public ChildItem[] Pointers { get; set; }
        }

        [BinarySchema]
        public partial class ChildItem : IBinaryConvertible {
          public byte Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x17 / 23 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: IntField (2 B, U16 -&gt; int)<br/>
        ///     - 0x02: FloatField (2 B, F16 -&gt; float)<br/>
        ///     - 0x04: BoolField (1 B, U8 -&gt; bool)<br/>
        ///     - 0x05: If (Immediate) (1 B, U8 -&gt; bool)<br/>
        ///     - 0x06: OptField (4 B, I32, if Immediate)<br/>
        ///     - (indeterminate): Text.Length (1 B, U8)<br/>
        ///     - (indeterminate): Text (variable, ASCII)<br/>
        ///     - (indeterminate): Items.Length (2 B, U16)<br/>
        ///     - (indeterminate): Items (variable, U32[])<br/>
        ///     - (indeterminate): ByteLenItems.Length (1 B, U8, byte count)<br/>
        ///     - (indeterminate): ByteLenItems (variable, U16[])<br/>
        ///     - (indeterminate): ScopedChild.Size (2 B, U16)<br/>
        ///     - (indeterminate): ScopedChild (1 B, ChildItem)<br/>
        ///     - (indeterminate): Pointers (10 B, ChildItem[], pointers: U32)<br/>
        /// </remarks>
        public partial class TypeOfWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.asserts;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class TypeOfWrapper {
          public void Read(IBinaryReader br) {
            this.IntField = (int) br.ReadUInt16();
            this.FloatField = br.ReadHalf();
            this.BoolField = br.ReadByte() != 0;
            {
              var b = br.ReadByte() != 0;
              if (b) {
                this.OptField = br.ReadInt32();
              }
              else {
                this.OptField = null;
              }
            }
            {
              var l = br.ReadByte();
              this.Text = br.ReadString(l);
            }
            {
              var c = br.ReadUInt16();
              this.Items = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Items, c);
            }
            br.ReadUInt32s(this.Items);
            {
              var c = br.ReadByte();
              Asserts.True(c % 2 == 0);
              this.ByteLenItems = SequencesUtil.AllocateOrReuseUnmanagedArray(this.ByteLenItems, c / 2);
            }
            br.ReadUInt16s(this.ByteLenItems);
            {
              var subSize = br.ReadUInt16();
              var _scopedEnd = br.BeginScopedRead(subSize);
              try {
                this.ScopedChild.Read(br);
              }
              finally {
                br.EndScopedRead();
                br.Position = _scopedEnd;
              }
            }
            this.Pointers = SequencesUtil.AllocateOrReuseArray(this.Pointers, 2);
            for (var i = 0; i < this.Pointers.Length; ++i) {
              var ptr = br.ReadUInt32();
              var _prevPos = br.Position;
              br.Position = ptr;
              var e = new ChildItem();
              e.Read(br);
              this.Pointers[i] = e;
              br.Position = _prevPos;
            }
          }
        }

        """);
  }

  [Test]
  public void TestGenericWireAttributesCodegen() {
    BinarySchemaTestUtil.AssertReaderGenerated(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class GenericWrapper : IBinaryDeserializable {
          [IntegerFormat<ushort>]
          public int IntField { get; set; }

          [NumberFormat<Half>]
          public float FloatField { get; set; }

          [IntegerFormat<byte>]
          public bool BoolField { get; set; }

          [If<byte>]
          public int? OptField { get; set; }

          [CharCount<byte>]
          public string Text { get; set; } = "";

          [ElementCount<ushort>]
          public uint[] Items { get; set; }

          [SequenceByteCount<byte>]
          public ushort[] ByteLenItems { get; set; }

          [ScopedSize<ushort>]
          public ChildItem ScopedChild { get; set; }

          [ElementCount((uint) 2)]
          [PointersToElements<uint>]
          public ChildItem[] Pointers { get; set; }

          [ElementCount((uint) 2)]
          [PointersToElementsOrNull<ushort>(0xFFFF)]
          public ChildItem?[] OrNullPointers { get; set; }

          [ElementCount((uint) 2)]
          [RPointersToElements<uint>]
          public ChildItem[] RPointers { get; set; }

          [ElementCount((uint) 2)]
          [RPointersToElementsOrNull<ushort>(0)]
          public ChildItem?[] ROrNullPointers { get; set; }

          public GenericBitField Flags { get; set; }
        }

        [BitFieldSchema<ushort>]
        [BigEndian]
        public partial struct GenericBitField : IBinaryConvertible {
          [Bits(4)]
          public partial byte Low { get; set; }

          [Bits(12)]
          public partial ushort High { get; set; }
        }

        [BinarySchema]
        public partial class ChildItem : IBinaryConvertible {
          public byte Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2B / 43 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: IntField (2 B, U16 -&gt; int)<br/>
        ///     - 0x02: FloatField (2 B, F16 -&gt; float)<br/>
        ///     - 0x04: BoolField (1 B, U8 -&gt; bool)<br/>
        ///     - 0x05: If (Immediate) (1 B, U8 -&gt; bool)<br/>
        ///     - 0x06: OptField (4 B, I32, if Immediate)<br/>
        ///     - (indeterminate): Text.Length (1 B, U8)<br/>
        ///     - (indeterminate): Text (variable, ASCII)<br/>
        ///     - (indeterminate): Items.Length (2 B, U16)<br/>
        ///     - (indeterminate): Items (variable, U32[])<br/>
        ///     - (indeterminate): ByteLenItems.Length (1 B, U8, byte count)<br/>
        ///     - (indeterminate): ByteLenItems (variable, U16[])<br/>
        ///     - (indeterminate): ScopedChild.Size (2 B, U16)<br/>
        ///     - (indeterminate): ScopedChild (1 B, ChildItem)<br/>
        ///     - (indeterminate): Pointers (10 B, ChildItem[], pointers: U32)<br/>
        ///     - (indeterminate): OrNullPointers (variable, ChildItem[], pointers: U16)<br/>
        ///     - (indeterminate): RPointers (10 B, ChildItem[], pointers: U32)<br/>
        ///     - (indeterminate): ROrNullPointers (variable, ChildItem[], pointers: U16)<br/>
        ///     - (indeterminate): Flags (2 B, GenericBitField)<br/>
        /// </remarks>
        public partial class GenericWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.asserts;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class GenericWrapper {
          public void Read(IBinaryReader br) {
            this.IntField = (int) br.ReadUInt16();
            this.FloatField = br.ReadHalf();
            this.BoolField = br.ReadByte() != 0;
            {
              var b = br.ReadByte() != 0;
              if (b) {
                this.OptField = br.ReadInt32();
              }
              else {
                this.OptField = null;
              }
            }
            {
              var l = br.ReadByte();
              this.Text = br.ReadString(l);
            }
            {
              var c = br.ReadUInt16();
              this.Items = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Items, c);
            }
            br.ReadUInt32s(this.Items);
            {
              var c = br.ReadByte();
              Asserts.True(c % 2 == 0);
              this.ByteLenItems = SequencesUtil.AllocateOrReuseUnmanagedArray(this.ByteLenItems, c / 2);
            }
            br.ReadUInt16s(this.ByteLenItems);
            {
              var subSize = br.ReadUInt16();
              var _scopedEnd = br.BeginScopedRead(subSize);
              try {
                this.ScopedChild.Read(br);
              }
              finally {
                br.EndScopedRead();
                br.Position = _scopedEnd;
              }
            }
            this.Pointers = SequencesUtil.AllocateOrReuseArray(this.Pointers, 2);
            for (var i = 0; i < this.Pointers.Length; ++i) {
              var ptr = br.ReadUInt32();
              var _prevPos = br.Position;
              br.Position = ptr;
              var e = new ChildItem();
              e.Read(br);
              this.Pointers[i] = e;
              br.Position = _prevPos;
            }
            this.OrNullPointers = SequencesUtil.AllocateOrReuseArray(this.OrNullPointers, 2);
            for (var i = 0; i < this.OrNullPointers.Length; ++i) {
              var ptr = br.ReadUInt16();
              if (ptr == 65535) {
                this.OrNullPointers[i] = null;
                continue;
              }
              var _prevPos = br.Position;
              br.Position = ptr;
              var e = new ChildItem();
              e.Read(br);
              this.OrNullPointers[i] = e;
              br.Position = _prevPos;
            }
            this.RPointers = SequencesUtil.AllocateOrReuseArray(this.RPointers, 2);
            for (var i = 0; i < this.RPointers.Length; ++i) {
              var ptr = br.ReadUInt32();
              var _prevPos = br.Position;
              br.Position = ptr;
              var e = new ChildItem();
              e.Read(br);
              this.RPointers[i] = e;
              br.Position = _prevPos;
            }
            this.ROrNullPointers = SequencesUtil.AllocateOrReuseArray(this.ROrNullPointers, 2);
            for (var i = 0; i < this.ROrNullPointers.Length; ++i) {
              var ptr = br.ReadUInt16();
              if (ptr == 0) {
                this.ROrNullPointers[i] = null;
                continue;
              }
              var _prevPos = br.Position;
              br.Position = ptr;
              var e = new ChildItem();
              e.Read(br);
              this.ROrNullPointers[i] = e;
              br.Position = _prevPos;
            }
            {
              var value = this.Flags;
              value.Read(br);
              this.Flags = value;
            }
          }
        }

        """);
  }

  [Test]
  public void TestUnsupportedWireTypeDiagnostics() {
    var src = """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadWireTypes : IBinaryConvertible {
          [IntegerFormat(typeof(string))]
          public int A { get; set; }

          [NumberFormat<bool>]
          public float B { get; set; }

          [ElementCount<string>]
          public byte[] C { get; set; }

          [If<bool>]
          public int? D { get; set; }
        }
        """;
    var diagnostics = BinarySchemaTestUtil.GetAllDiagnostics(src);
    BinarySchemaTestUtil.AssertDiagnostics(
        diagnostics,
        WireTypeValidator.UNSUPPORTED_INTEGER_WIRE_TYPE_RULE.DiagnosticDescriptor,
        WireTypeValidator.UNSUPPORTED_NUMBER_WIRE_TYPE_RULE.DiagnosticDescriptor,
        WireTypeValidator.UNSUPPORTED_INTEGER_WIRE_TYPE_RULE.DiagnosticDescriptor,
        WireTypeValidator.UNSUPPORTED_INTEGER_WIRE_TYPE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestBitFieldGenericAndUnsupportedBackingType() {
    var src = """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema<ushort>]
        [BigEndian]
        public partial struct ValidGenericBitField : IBinaryConvertible {
          [Bits(4)]
          public partial byte Low { get; set; }

          [Bits(12)]
          public partial ushort High { get; set; }
        }

        [BitFieldSchema<float>]
        public partial struct InvalidGenericBitField : IBinaryConvertible {
          [Bits(4)]
          public partial byte Low { get; set; }
        }
        """;

    var compilation = BinarySchemaTestUtil.Compilation.Clone()
        .AddSyntaxTrees(CSharpSyntaxTree.ParseText(src));
    var driver = CSharpGeneratorDriver.Create(new BitFieldGenerator());
    driver.RunGeneratorsAndUpdateCompilation(
        compilation,
        out _,
        out ImmutableArray<Diagnostic> genDiagnostics);

    BinarySchemaTestUtil.AssertDiagnostics(
        genDiagnostics,
        BitFieldValidator.BITFIELD_BACKING_TYPE_INVALID_RULE.DiagnosticDescriptor);

    Assert.IsTrue(
        genDiagnostics[0].GetMessage().Contains("float"),
        $"Expected message to mention 'float' but got: {genDiagnostics[0].GetMessage()}");

    BinarySchemaTestUtil.AssertReaderGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class GenericBitFieldHost : IBinaryConvertible {
          public ValidGenericBitField Flags { get; set; }
        }

        [BitFieldSchema<ushort>]
        [BigEndian]
        public partial struct ValidGenericBitField : IBinaryConvertible {
          [Bits(4)]
          public partial byte Low { get; set; }

          [Bits(12)]
          public partial ushort High { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x2 (2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Flags (2 B, ValidGenericBitField)<br/>
        /// </remarks>
        public partial class GenericBitFieldHost {
          public const int SCHEMA_SIZE = 0x2;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class GenericBitFieldHost {
          public void Read(IBinaryReader br) {
            {
              var value = this.Flags;
              value.Read(br);
              this.Flags = value;
            }
          }
        }

        """);
  }

  [Test]
  public void TestAllPrimitiveWireTypesSupportedInTypeOfAttributes() {
    var gen = BinarySchemaTestUtil.GenerateAll(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class AllTypeOfFormats : IBinaryConvertible {
          [IntegerFormat(typeof(sbyte))] public int I8 { get; set; }
          [IntegerFormat(typeof(byte))] public int U8 { get; set; }
          [IntegerFormat(typeof(short))] public int I16 { get; set; }
          [IntegerFormat(typeof(ushort))] public int U16 { get; set; }
          [IntegerFormat(typeof(int))] public long I32 { get; set; }
          [IntegerFormat(typeof(uint))] public long U32 { get; set; }
          [IntegerFormat(typeof(long))] public long I64 { get; set; }
          [IntegerFormat(typeof(ulong))] public ulong U64 { get; set; }
          [NumberFormat(typeof(float))] public double F32 { get; set; }
          [NumberFormat(typeof(double))] public float F64 { get; set; }
          [NumberFormat(typeof(Half))] public float F16 { get; set; }
        }
        """);

    Assert.That(gen.Reader, Does.Contain("ReadSByte()"));
    Assert.That(gen.Reader, Does.Contain("ReadDouble()"));
    Assert.That(gen.Reader, Does.Contain("ReadHalf()"));

    var badWire = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadTypeOfWire : IBinaryDeserializable {
          [NumberFormat(typeof(string))]
          public float BadFloat { get; set; }
        }
        """);
    Assert.That(
        badWire.Select(d => d.Id),
        Does.Contain(WireTypeValidator.UNSUPPORTED_NUMBER_WIRE_TYPE_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestRuntimeWireTypeAttributeConstructors() {
    Type[] intTypes = [
        typeof(sbyte), typeof(byte), typeof(short), typeof(ushort),
        typeof(int), typeof(uint), typeof(long), typeof(ulong)
    ];
    foreach (var t in intTypes) {
      Assert.AreNotEqual(IntegerType.Undefined, new IntegerFormatAttribute(t).IntegerType);
      Assert.AreNotEqual(NumberType.Undefined, new NumberFormatAttribute(t).NumberType);
    }

    Assert.AreEqual(IntegerType.Undefined, new IntegerFormatAttribute(typeof(string)).IntegerType);
    Assert.AreEqual(NumberType.Single, new NumberFormatAttribute(typeof(float)).NumberType);
    Assert.AreEqual(NumberType.Double, new NumberFormatAttribute(typeof(double)).NumberType);
    Assert.AreEqual(NumberType.Half, new NumberFormatAttribute(typeof(Half)).NumberType);
    Assert.AreEqual(NumberType.Undefined, new NumberFormatAttribute(typeof(string)).NumberType);
  }

  [Test]
  public void TestChunkLoopAndSwitchOnElementsGenericAttributes() {
    const string usingsAndNamespace =
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        """;

    const string commonTypes =
        """
        public enum ItemKind : byte { A = 1, B = 2 }

        public interface ILeaf : IBinaryConvertible;

        [BinarySchema]
        public partial class LeafA : ILeaf { public int V { get; set; } }

        [BinarySchema]
        public partial class LeafB : ILeaf { public short S { get; set; } }
        """;

    var enumChunkGen = BinarySchemaTestUtil.GenerateAll(
        $$"""
        {{usingsAndNamespace}}

        [BinarySchema]
        [Chunks<ItemKind>(IntegerType.UInt16, Align = 4)]
        public partial class EnumChunkHost : IBinaryConvertible {
          [ChunkCase(ItemKind.A)]
          public partial LeafA? ItemA { get; }

          [ChunkCase(ItemKind.B)]
          public partial IReadOnlyList<LeafB> ItemBs { get; }
        }

        {{commonTypes}}
        """);
    Assert.That(enumChunkGen.Reader, Does.Contain("br.ReadUInt16()"));
    Assert.That(enumChunkGen.Reader, Does.Contain("br.Align(4)"));

    var stringChunkGen = BinarySchemaTestUtil.GenerateAll(
        $$"""
        {{usingsAndNamespace}}

        [BinarySchema]
        [Chunks<string>(TagCharCount = 4)]
        public partial class StringChunkHost : IBinaryConvertible {
          [ChunkCase("LFA ")]
          public partial LeafA? ItemA { get; }
        }

        {{commonTypes}}
        """);
    Assert.That(stringChunkGen.Reader, Does.Contain("SchemaBinaryTagHelper.ReadPackedAsciiTag32(br, 4)"));

    var switchGen = BinarySchemaTestUtil.GenerateAll(
        $$"""
        {{usingsAndNamespace}}

        [BinarySchema]
        public partial class SwitchElementsHost : IBinaryConvertible {
          [WElementCountOf(nameof(Items))]
          private byte count_;

          [RElementCount(nameof(count_))]
          [SwitchOnElements<ItemKind>(SizeType = IntegerType.UInt16)]
          [SwitchCase(ItemKind.A, typeof(LeafA))]
          [SwitchCase(ItemKind.B, typeof(LeafB))]
          public ILeaf[] Items { get; set; } = [];

          [WElementCountOf(nameof(Ids))]
          private byte idCount_;

          [RElementCount(nameof(idCount_))]
          [SwitchOnElements<uint>]
          [SwitchCase(1u, typeof(LeafA))]
          [SwitchDefault(null)]
          public ILeaf?[] Ids { get; set; } = [];
        }

        {{commonTypes}}
        """);
    Assert.That(switchGen.Reader, Does.Contain("switch (_tag)"));
    Assert.That(switchGen.Reader, Does.Contain("br.ReadUInt32()"));

    var badGen = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Chunks<float>]
        public partial class BadChunkTag : IBinaryDeserializable {
          [ChunkCase(1)]
          public Leaf? Item { get; set; }
        }

        [BinarySchema]
        public partial class BadSwitchTag : IBinaryDeserializable {
          [RUntilEof]
          [SwitchOnElements<float>]
          [SwitchDefault(typeof(Leaf))]
          public Leaf[] Items { get; set; } = [];
        }

        [BinarySchema]
        public partial class Leaf : IBinaryDeserializable { public int V { get; set; } }
        """);

    Assert.That(
        badGen.Select(d => d.Id),
        Does.Contain(validators.ChunksValidator.CHUNKS_INVALID_TAG_TYPE_RULE.DiagnosticDescriptor.Id));
    Assert.That(
        badGen.Select(d => d.Id),
        Does.Contain(validators.UnionValidator.INLINE_SWITCH_INVALID_TAG_TYPE_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestTransformBinaryConverterAndInnerGenericAttributes() {
    var gen = BinarySchemaTestUtil.GenerateAll(
        """
        using System;
        using System.Buffers;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class FlipTransform : IBinaryTransform {
          public void Decode(ReadOnlySpan<byte> encoded, IBufferWriter<byte> decoded)
            => decoded.Write(encoded);
          public void Encode(ReadOnlySpan<byte> decoded, IBufferWriter<byte> encoded)
            => encoded.Write(decoded);
        }

        public sealed class IntWrapConverter : IBinaryConverter<int> {
          public int Read(IBinaryReader br) => br.ReadInt32();
          public void Write(IBinaryWriter bw, int value) => bw.WriteInt32(value);
        }

        [BinarySchema]
        [Transform<FlipTransform>]
        public partial class TransformedHost : IBinaryConvertible {
          [BinaryConverter<IntWrapConverter>]
          public int Converted { get; set; }

          [ScopedSize(IntegerType.UInt16)]
          [Transform<FlipTransform>]
          public Payload Inner { get; } = new();

          [ElementCount<byte>]
          [InnerElementCount<byte>]
          public short[][] Jagged { get; set; } = [];

          [ElementCount<byte>]
          [InnerCharCount<byte>]
          public string[] Labels { get; set; } = [];
        }

        [BinarySchema]
        public partial class Payload : IBinaryConvertible {
          public byte X { get; set; }
        }
        """);

    Assert.That(gen.Reader, Does.Contain("BeginTransformRead(static (_raw, _out) => __schemaTransform.Decode(_raw, _out))"));
    Assert.That(gen.Writer, Does.Contain("BeginTransformWrite()"));
    Assert.That(gen.Reader, Does.Contain("__schemaConverter_Converted.Read(br)"));
    Assert.That(gen.Writer, Does.Contain("__schemaConverter_Converted.Write(bw, this.Converted)"));

    var badConv = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class WrongConverter : IBinaryConverter<string> {
          public string Read(IBinaryReader br) => "";
          public void Write(IBinaryWriter bw, string value) { }
        }

        [BinarySchema]
        public partial class BadGenericConverter : IBinaryConvertible {
          [BinaryConverter<WrongConverter>]
          public int Converted { get; set; }
        }
        """);

    BinarySchemaTestUtil.AssertDiagnostics(
        badConv,
        validators.ExtensionFeatureValidators.BINARY_CONVERTER_INVALID_TYPE_RULE.DiagnosticDescriptor);
  }
}
