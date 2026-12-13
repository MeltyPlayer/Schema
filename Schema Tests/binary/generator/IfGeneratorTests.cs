using NUnit.Framework;


namespace schema.binary.text;

internal class IfGeneratorTests {
  [Test]
  public void TestIf() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper : IBinaryConvertible {
          [If(IntegerType.Byte)]
          public A? ImmediateValue { get; set; }
        
          [If(IntegerType.Byte)]
          [ElementCount(4)]
          public A[]? NullableArray { get; set; }
        
          [IntegerFormat(IntegerType.Byte)]
          private bool Field { get; set; }
        
          [RIf(nameof(Field))]
          public int? OtherValue { get; set; }
        }

        public class A : IBinaryConvertible { }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x3 / 3 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: If (Immediate) (1 B, U8 -&gt; bool)<br/>
        ///     - 0x01: ImmediateValue (variable, A, if Immediate)<br/>
        ///     - (indeterminate): If (Immediate) (1 B, U8 -&gt; bool)<br/>
        ///     - (indeterminate): NullableArray (variable, A[4], if Immediate)<br/>
        ///     - (indeterminate): Field (1 B, U8 -&gt; bool)<br/>
        ///     - (indeterminate): OtherValue (4 B, I32, if Field)<br/>
        /// </remarks>
        public partial class ByteWrapper;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class ByteWrapper {
          public void Read(IBinaryReader br) {
            {
              var b = br.ReadByte() != 0;
              if (b) {
                this.ImmediateValue = br.ReadNew<A>();
              }
              else {
                this.ImmediateValue = null;
              }
            }
            {
              var b = br.ReadByte() != 0;
              if (b) {
                this.NullableArray = SequencesUtil.AllocateOrReuseArray(this.NullableArray, 4);
                for (var i = 0; i < this.NullableArray.Length; ++i) {
                  var e = this.NullableArray[i] ??= new A();
                  e.Read(br);
                }
              }
              else {
                this.NullableArray = null;
              }
            }
            this.Field = br.ReadByte() != 0;
            if (this.Field) {
              this.OtherValue = br.ReadInt32();
            }
            else {
              this.OtherValue = null;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ByteWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.WriteByte((byte) (this.ImmediateValue != null ? 1 : 0));
              if (this.ImmediateValue != null) {
                bw.MarkStartOfMember("ImmediateValue");
                this.ImmediateValue.Write(bw);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("ImmediateValue");
                bw.MarkEndOfMember();
              }
              bw.WriteByte((byte) (this.NullableArray != null ? 1 : 0));
              if (this.NullableArray != null) {
                bw.MarkStartOfMember("NullableArray");
                foreach (var e in this.NullableArray) {
                  e.Write(bw);
                }
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("NullableArray");
                bw.MarkEndOfMember();
              }
              bw.MarkStartOfMember("Field");
              bw.WriteByte((byte) (this.Field ? 1 : 0));
              bw.MarkEndOfMember();
              if (this.OtherValue != null) {
                bw.MarkStartOfMember("OtherValue");
                bw.WriteInt32(this.OtherValue.Value);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("OtherValue");
                bw.MarkEndOfMember();
              }
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestIfWithPrivateSetter() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper : IBinaryConvertible {
          [IntegerFormat(IntegerType.Byte)]
          public bool Field { get; private set; }
        
          [RIf(nameof(Field))]
          public int? OtherValue { get; set; }
        }

        public class A : IBinaryConvertible { }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (1 B, U8 -&gt; bool)<br/>
        ///     - 0x01: OtherValue (4 B, I32, if Field)<br/>
        /// </remarks>
        public partial class ByteWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ByteWrapper {
          public void Read(IBinaryReader br) {
            this.Field = br.ReadByte() != 0;
            if (this.Field) {
              this.OtherValue = br.ReadInt32();
            }
            else {
              this.OtherValue = null;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ByteWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteByte((byte) (this.Field ? 1 : 0));
              bw.MarkEndOfMember();
              if (this.OtherValue != null) {
                bw.MarkStartOfMember("OtherValue");
                bw.WriteInt32(this.OtherValue.Value);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("OtherValue");
                bw.MarkEndOfMember();
              }
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestUsingBoolFromChild() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class ByteWrapper : IBinaryConvertible {
          public Wrapper Field { get; set; }
      
          [RIf(nameof(Field.Bool))]
          public int? OtherValue { get; set; }
        }
      
        public class Wrapper : IBinaryConvertible {
          public bool Bool { get; private set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, Wrapper)<br/>
        ///     - (indeterminate): OtherValue (4 B, I32, if Field.Bool)<br/>
        /// </remarks>
        public partial class ByteWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class ByteWrapper {
          public void Read(IBinaryReader br) {
            this.Field.Read(br);
            if (this.Field.Bool) {
              this.OtherValue = br.ReadInt32();
            }
            else {
              this.OtherValue = null;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ByteWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              this.Field.Write(bw);
              bw.MarkEndOfMember();
              if (this.OtherValue != null) {
                bw.MarkStartOfMember("OtherValue");
                bw.WriteInt32(this.OtherValue.Value);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("OtherValue");
                bw.MarkEndOfMember();
              }
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestIfWithAlignStartOnNullableContainer() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [If(IntegerType.Byte)]
          [AlignStart(4)]
          public A? ImmediateValue { get; set; }

          [IntegerFormat(IntegerType.Byte)]
          private bool Flag { get; set; }

          [RIf(nameof(Flag))]
          [AlignStart(4)]
          public A? OtherContainer { get; set; }
        }

        public class A : IBinaryConvertible { }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: If (Immediate) (1 B, U8 -&gt; bool)<br/>
        ///     - 0x01: Align(4)<br/>
        ///     - (indeterminate): ImmediateValue (variable, A, if Immediate)<br/>
        ///     - (indeterminate): Flag (1 B, U8 -&gt; bool)<br/>
        ///     - (indeterminate): Align(4)<br/>
        ///     - (indeterminate): OtherContainer (variable, A, if Flag)<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            {
              var b = br.ReadByte() != 0;
              if (b) {
                br.Align(4);
                this.ImmediateValue = br.ReadNew<A>();
              }
              else {
                this.ImmediateValue = null;
              }
            }
            this.Flag = br.ReadByte() != 0;
            if (this.Flag) {
              br.Align(4);
              this.OtherContainer = br.ReadNew<A>();
            }
            else {
              this.OtherContainer = null;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.WriteByte((byte) (this.ImmediateValue != null ? 1 : 0));
              if (this.ImmediateValue != null) {
                bw.Align(4);
                bw.MarkStartOfMember("ImmediateValue");
                this.ImmediateValue.Write(bw);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("ImmediateValue");
                bw.MarkEndOfMember();
              }
              bw.MarkStartOfMember("Flag");
              bw.WriteByte((byte) (this.Flag ? 1 : 0));
              bw.MarkEndOfMember();
              if (this.OtherContainer != null) {
                bw.Align(4);
                bw.MarkStartOfMember("OtherContainer");
                this.OtherContainer.Write(bw);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("OtherContainer");
                bw.MarkEndOfMember();
              }
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestRIfShortcutsAndWHasValueCodegen() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [Flags]
        public enum ItemFlags : uint {
          HasExtra = 1 << 2,
        }

        [BinarySchema]
        public partial class ShortcutPacket : IBinaryConvertible {
          [WHasValue(nameof(PairedValue))]
          private byte hasPaired_;

          [IntegerFormat(IntegerType.Byte)]
          public bool SkipTag { get; private set; }

          public ItemFlags Flags { get; private set; }
          public ushort Version { get; private set; }

          [RIf(nameof(hasPaired_), IfCompare.NotEqual, 0)]
          public int? PairedValue { get; set; }

          [RIfNot(nameof(SkipTag))]
          public short? Tag { get; set; }

          [RIfFlag(nameof(Flags), ItemFlags.HasExtra)]
          public byte? ExtraByte { get; set; }

          [RIf(nameof(Version), IfCompare.GreaterOrEqual, 3)]
          public uint? SinceV3 { get; set; }
        }
        """);
    Assert.IsEmpty(parsed.Diagnostics);
    var readerCode = new BinarySchemaReaderGenerator().Generate(parsed);
    var writerCode = new BinarySchemaWriterGenerator().Generate(parsed);
    StringAssert.Contains("if (this.hasPaired_ != ((byte)0))", readerCode);
    StringAssert.Contains("if (!this.SkipTag)", readerCode);
    StringAssert.Contains("if ((this.Flags & ((ItemFlags)4U)) != 0)", readerCode);
    StringAssert.Contains("if (this.Version >= ((ushort)3))", readerCode);
    StringAssert.Contains("bw.WriteByte((byte) (this.PairedValue != null ? 1 : 0))", writerCode);
  }
}