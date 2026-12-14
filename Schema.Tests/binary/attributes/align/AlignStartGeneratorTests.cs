using NUnit.Framework;


namespace schema.binary.attributes;

internal class AlignStartGeneratorTests {
  [Test]
  public void TestConstAlign() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class AlignWrapper : IBinaryConvertible {
          [AlignStart(0x2)]
          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Align(2)<br/>
        ///     - (indeterminate): Field (1 B, U8)<br/>
        /// </remarks>
        public partial class AlignWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Read(IBinaryReader br) {
            br.Align(2);
            this.Field = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.Align(2);
              bw.MarkStartOfMember("Field");
              bw.WriteByte(this.Field);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestOtherAlign() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class AlignWrapper : IBinaryConvertible {
          public uint Value { get; set; }
        
          [AlignStart(nameof(Value))]
          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x5 / 5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Value (4 B, U32)<br/>
        ///     - 0x04: Align(Value)<br/>
        ///     - (indeterminate): Field (1 B, U8)<br/>
        /// </remarks>
        public partial class AlignWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Read(IBinaryReader br) {
            this.Value = br.ReadUInt32();
            br.Align(this.Value);
            this.Field = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Value");
              bw.WriteUInt32(this.Value);
              bw.MarkEndOfMember();
              bw.Align(this.Value);
              bw.MarkStartOfMember("Field");
              bw.WriteByte(this.Field);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestNestedOtherAlign() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class AlignWrapper : IBinaryConvertible {
          public Wrapper Wrapper { get; set; }
        
          [AlignStart(nameof(Wrapper.Value))]
          public byte Field { get; set; }
        }

        public partial class Wrapper : IBinaryConvertible {
          public uint Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Wrapper (variable, Wrapper)<br/>
        ///     - (indeterminate): Align(Wrapper.Value)<br/>
        ///     - (indeterminate): Field (1 B, U8)<br/>
        /// </remarks>
        public partial class AlignWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Read(IBinaryReader br) {
            this.Wrapper.Read(br);
            br.Align(this.Wrapper.Value);
            this.Field = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Wrapper");
              this.Wrapper.Write(bw);
              bw.MarkEndOfMember();
              bw.Align(this.Wrapper.Value);
              bw.MarkStartOfMember("Field");
              bw.WriteByte(this.Field);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestAlignWithImmediate() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class AlignWrapper : IBinaryConvertible {
          [AlignStart(0x2)]
          [ElementCount(IntegerType.UInt32)]
          public int[] Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Align(2)<br/>
        ///     - (indeterminate): Field.Length (4 B, U32)<br/>
        ///     - (indeterminate): Field (variable, I32[])<br/>
        /// </remarks>
        public partial class AlignWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;
        
        public partial class AlignWrapper {
          public void Read(IBinaryReader br) {
            br.Align(2);
            {
              var c = br.ReadUInt32();
              this.Field = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Field, (int) c);
            }
            br.ReadInt32s(this.Field);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.Align(2);
              bw.WriteUInt32((uint) this.Field.Length);
              bw.MarkStartOfMember("Field");
              bw.WriteInt32s(this.Field);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestElementAlignStartAndEndOnSequence() {
    var gen = BinarySchemaTestUtil.GenerateAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SeqAlignHost : IBinaryConvertible {
          public byte Stride { get; set; }

          [ElementCount(3)]
          [ElementAlignStart(nameof(Stride))]
          [ElementAlignEnd(4, FillByte = 0xEE)]
          public uint[] Values { get; set; } = [];
        }
        """);

    Assert.That(gen.Offsets, Does.Not.Contain("SCHEMA_SIZE"));
    Assert.That(gen.Reader, Does.Not.Contain("br.ReadUInt32s"));
    Assert.That(gen.Reader, Does.Contain("br.Align(this.Stride);"));
    Assert.That(gen.Reader, Does.Contain("br.Align(4, 0xEE);"));
    Assert.That(gen.Writer, Does.Not.Contain("bw.WriteUInt32s"));
    Assert.That(gen.Writer, Does.Contain("bw.Align(this.Stride);"));
    Assert.That(gen.Writer, Does.Contain("bw.Align(4, 0xEE);"));
  }

  [Test]
  public void TestElementAlignOnSwitchOnElements() {
    var gen = BinarySchemaTestUtil.GenerateAll(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum ItemTag : uint { A = 1 }
        public interface IItem : IBinaryConvertible;

        [BinarySchema]
        public partial class SwitchAlignHost : IBinaryConvertible {
          [RUntilEof]
          [ElementAlignStart(4)]
          [ElementAlignEnd(8)]
          [SwitchOnElements<ItemTag>(SizeType = IntegerType.UInt32)]
          [SwitchCase(ItemTag.A, typeof(ItemA))]
          [SwitchDefault(null)]
          public List<IItem> Items { get; } = [];
        }

        [BinarySchema]
        public partial class ItemA : IItem { public byte X { get; set; } }
        """);

    Assert.That(gen.Reader, Does.Contain("br.Align(4);"));
    Assert.That(gen.Reader, Does.Contain("br.Position = _scopedEnd;"));
    Assert.That(gen.Reader, Does.Contain("br.Align(8);"));
    Assert.That(gen.Writer, Does.Contain("bw.Align(4);"));
    Assert.That(gen.Writer, Does.Contain("bw.Align(8);"));
  }

  [Test]
  public void TestElementAlignDiagnostics() {
    var diags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadElementAlignHost : IBinaryConvertible {
          [ElementAlignStart(4)]
          public int NotASequence { get; set; }

          [ElementCount(2)]
          [ElementAlignEnd(0)]
          public byte[] ZeroAlign { get; set; } = [];
        }
        """);

    BinarySchemaTestUtil.AssertDiagnostics(
        diags,
        validators.ScalingAndByteLengthValidator.ELEMENT_ALIGN_REQUIRES_SEQUENCE_RULE.DiagnosticDescriptor,
        validators.ScalingAndByteLengthValidator.ALIGN_MUST_BE_POSITIVE_RULE.DiagnosticDescriptor);
  }
}