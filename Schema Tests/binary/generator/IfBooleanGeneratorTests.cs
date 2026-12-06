using NUnit.Framework;


namespace schema.binary.text;

internal class IfBooleanGeneratorTests {
  [Test]
  public void TestIfBoolean() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper : IBinaryConvertible {
          [IfBoolean(SchemaIntegerType.BYTE)]
          public A? ImmediateValue { get; set; }
        
          [IfBoolean(SchemaIntegerType.BYTE)]
          [SequenceLengthSource(4)]
          public A[]? NullableArray { get; set; }
        
          [IntegerFormat(SchemaIntegerType.BYTE)]
          private bool Field { get; set; }
        
          [RIfBoolean(nameof(Field))]
          public int? OtherValue { get; set; }
        }

        public class A : IBinaryConvertible { }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - IfBoolean (Immediate): 0x0<br/>
        ///     - ImmediateValue: 0x1<br/>
        ///     - IfBoolean (Immediate): (indeterminate)<br/>
        ///     - NullableArray: (indeterminate)<br/>
        ///     - Field: (indeterminate)<br/>
        ///     - OtherValue: (indeterminate)<br/>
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
                this.NullableArray = SequencesUtil.CloneAndResizeSequence(this.NullableArray, 4);
                foreach (var e in this.NullableArray) {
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
            bw.WriteByte((byte) (this.ImmediateValue != null ? 1 : 0));
            if (this.ImmediateValue != null) {
              this.ImmediateValue.Write(bw);
            }
            bw.WriteByte((byte) (this.NullableArray != null ? 1 : 0));
            if (this.NullableArray != null) {
              foreach (var e in this.NullableArray) {
                e.Write(bw);
              }
            }
            bw.WriteByte((byte) (this.Field ? 1 : 0));
            if (this.OtherValue != null) {
              bw.WriteInt32(this.OtherValue.Value);
            }
          }
        }

        """);
  }

  [Test]
  public void TestIfBooleanWithPrivateSetter() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper : IBinaryConvertible {
          [IntegerFormat(SchemaIntegerType.BYTE)]
          public bool Field { get; private set; }
        
          [RIfBoolean(nameof(Field))]
          public int? OtherValue { get; set; }
        }

        public class A : IBinaryConvertible { }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field: 0x0<br/>
        ///     - OtherValue: 0x1<br/>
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
            bw.WriteByte((byte) (this.Field ? 1 : 0));
            if (this.OtherValue != null) {
              bw.WriteInt32(this.OtherValue.Value);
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
      
          [RIfBoolean(nameof(Field.Bool))]
          public int? OtherValue { get; set; }
        }
      
        public class Wrapper : IBinaryConvertible {
          public bool Bool { get; private set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field: 0x0<br/>
        ///     - OtherValue: (indeterminate)<br/>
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
            this.Field.Write(bw);
            if (this.OtherValue != null) {
              bw.WriteInt32(this.OtherValue.Value);
            }
          }
        }

        """);
  }

  [Test]
  public void TestIfBooleanWithAlignStartOnNullableContainer() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [IfBoolean(SchemaIntegerType.BYTE)]
          [AlignStart(4)]
          public A? ImmediateValue { get; set; }

          [IntegerFormat(SchemaIntegerType.BYTE)]
          private bool Flag { get; set; }

          [RIfBoolean(nameof(Flag))]
          [AlignStart(4)]
          public A? OtherContainer { get; set; }
        }

        public class A : IBinaryConvertible { }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - IfBoolean (Immediate): 0x0<br/>
        ///     - Align: 0x1<br/>
        ///     - ImmediateValue: (indeterminate)<br/>
        ///     - Flag: (indeterminate)<br/>
        ///     - Align: (indeterminate)<br/>
        ///     - OtherContainer: (indeterminate)<br/>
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
            bw.WriteByte((byte) (this.ImmediateValue != null ? 1 : 0));
            if (this.ImmediateValue != null) {
              bw.Align(4);
              this.ImmediateValue.Write(bw);
            }
            bw.WriteByte((byte) (this.Flag ? 1 : 0));
            if (this.OtherContainer != null) {
              bw.Align(4);
              this.OtherContainer.Write(bw);
            }
          }
        }

        """);
  }
}