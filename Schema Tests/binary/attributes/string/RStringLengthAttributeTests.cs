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
          [WLengthOfString(nameof(Field)]
          private int length;
        
          [RStringLength(nameof(length)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - length: 0x0<br/>
        ///     - Field: 0x4<br/>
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
            this.Field = br.ReadString(length);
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
          [WLengthOfString(nameof(this.Field)]
          private int length;
        
          [RStringLength(nameof(this.length)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - length: 0x0<br/>
        ///     - Field: 0x4<br/>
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
            this.Field = br.ReadString(length);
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
          [WLengthOfString(nameof(ImmediateLengthWrapper.Field)]
          private int length;
        
          [RStringLength(nameof(ImmediateLengthWrapper.length)]
          public string Field { get; set; }
        }

        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - length: 0x0<br/>
        ///     - Field: 0x4<br/>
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
            this.Field = br.ReadString(length);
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
          [WLengthOfString(nameof(foo.bar.ImmediateLengthWrapper.Field)]
          private int length;
        
          [RStringLength(nameof(foo.bar.ImmediateLengthWrapper.length)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - length: 0x0<br/>
        ///     - Field: 0x4<br/>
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
            this.Field = br.ReadString(length);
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
          [WLengthOfString(nameof(bar.ImmediateLengthWrapper.Field)]
          private int length;
        
          [RStringLength(nameof(bar.ImmediateLengthWrapper.length)]
          public string Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - length: 0x0<br/>
        ///     - Field: 0x4<br/>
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
            this.Field = br.ReadString(length);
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