using NUnit.Framework;


namespace schema.binary.attributes;

internal class RStringLengthAttributeTests {
  [Test]
  public void TestOther() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ImmediateLengthWrapper : IBinaryConvertible {
          [WCharCountOf(nameof(Field)]
          private int length;
        
          [RCharCount(nameof(length)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: length (4 B, I32, char count -&gt; Field)<br/>
        ///     - 0x04: Field (variable, ASCII)<br/>
        /// </remarks>
        public partial class ImmediateLengthWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Read(IBinaryReader br) {
            this.length = br.ReadInt32();
            this.Field = br.ReadString(this.length);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("length");
              bw.WriteInt32(Field.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Field");
              bw.WriteString(this.Field);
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
  public void TestOtherViaThis() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ImmediateLengthWrapper : IBinaryConvertible {
          [WCharCountOf(nameof(this.Field)]
          private int length;
        
          [RCharCount(nameof(this.length)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: length (4 B, I32, char count -&gt; Field)<br/>
        ///     - 0x04: Field (variable, ASCII)<br/>
        /// </remarks>
        public partial class ImmediateLengthWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Read(IBinaryReader br) {
            this.length = br.ReadInt32();
            this.Field = br.ReadString(this.length);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("length");
              bw.WriteInt32(Field.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Field");
              bw.WriteString(this.Field);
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
  public void TestOtherViaName() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ImmediateLengthWrapper : IBinaryConvertible {
          [WCharCountOf(nameof(ImmediateLengthWrapper.Field)]
          private int length;
        
          [RCharCount(nameof(ImmediateLengthWrapper.length)]
          public string Field { get; set; }
        }

        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: length (4 B, I32, char count -&gt; Field)<br/>
        ///     - 0x04: Field (variable, ASCII)<br/>
        /// </remarks>
        public partial class ImmediateLengthWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class ImmediateLengthWrapper {
          public void Read(IBinaryReader br) {
            this.length = br.ReadInt32();
            this.Field = br.ReadString(this.length);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("length");
              bw.WriteInt32(Field.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Field");
              bw.WriteString(this.Field);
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
  public void TestOtherViaFullyQualifiedName() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ImmediateLengthWrapper : IBinaryConvertible {
          [WCharCountOf(nameof(foo.bar.ImmediateLengthWrapper.Field)]
          private int length;
        
          [RCharCount(nameof(foo.bar.ImmediateLengthWrapper.length)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: length (4 B, I32, char count -&gt; Field)<br/>
        ///     - 0x04: Field (variable, ASCII)<br/>
        /// </remarks>
        public partial class ImmediateLengthWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Read(IBinaryReader br) {
            this.length = br.ReadInt32();
            this.Field = br.ReadString(this.length);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("length");
              bw.WriteInt32(Field.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Field");
              bw.WriteString(this.Field);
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
  public void TestOtherViaPartiallyQualifiedName() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ImmediateLengthWrapper : IBinaryConvertible {
          [WCharCountOf(nameof(bar.ImmediateLengthWrapper.Field)]
          private int length;
        
          [RCharCount(nameof(bar.ImmediateLengthWrapper.length)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: length (4 B, I32, char count -&gt; Field)<br/>
        ///     - 0x04: Field (variable, ASCII)<br/>
        /// </remarks>
        public partial class ImmediateLengthWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Read(IBinaryReader br) {
            this.length = br.ReadInt32();
            this.Field = br.ReadString(this.length);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("length");
              bw.WriteInt32(Field.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Field");
              bw.WriteString(this.Field);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}