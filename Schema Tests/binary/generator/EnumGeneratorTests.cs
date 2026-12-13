using NUnit.Framework;


namespace schema.binary.text;

internal class EnumGeneratorTests {
  [Test]
  public void TestReadEnum() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        enum A {}

        enum B : int {
        }

        [BinarySchema]
        public partial class EnumWrapper {
          [IntegerFormat(IntegerType.Byte)]
          public A fieldA;
        
          public B fieldB;
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: fieldA (1 B, U8 -&gt; A)<br/>
        ///     - 0x01: fieldB (4 B, I32 -&gt; B)<br/>
        /// </remarks>
        public partial class EnumWrapper {
          public const int SCHEMA_SIZE = 0x5;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EnumWrapper {
          public void Read(IBinaryReader br) {
            this.fieldA = (A) br.ReadByte();
            this.fieldB = (B) br.ReadInt32();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EnumWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("fieldA");
              bw.WriteByte((byte) this.fieldA);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("fieldB");
              bw.WriteInt32((int) this.fieldB);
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
  public void TestAssertEnum() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        enum A {}
      
        enum B : int {
        }
       
        [BinarySchema]
        public partial class EnumWrapper {
          [IntegerFormat(IntegerType.Byte)]
          public readonly A fieldA;
      
          public readonly B fieldB;
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: fieldA (1 B, U8 -&gt; A)<br/>
        ///     - 0x01: fieldB (4 B, I32 -&gt; B)<br/>
        /// </remarks>
        public partial class EnumWrapper {
          public const int SCHEMA_SIZE = 0x5;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class EnumWrapper {
          public void Read(IBinaryReader br) {
            br.AssertByte((byte) this.fieldA);
            br.AssertInt32((int) this.fieldB);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EnumWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("fieldA");
              bw.WriteByte((byte) this.fieldA);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("fieldB");
              bw.WriteInt32((int) this.fieldB);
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
  public void TestReadEnumArray() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        enum A {}

        enum B : int {
        }

        [BinarySchema]
        public partial class EnumWrapper {
          [IntegerFormat(IntegerType.Byte)]
          public readonly A[] fieldA = new A[5];
        
          public readonly B[] fieldB = new B[5];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: fieldA (variable, U8 -&gt; A[])<br/>
        ///     - (indeterminate): fieldB (variable, I32 -&gt; B[])<br/>
        /// </remarks>
        public partial class EnumWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EnumWrapper {
          public void Read(IBinaryReader br) {
            for (var i = 0; i < this.fieldA.Length; ++i) {
              this.fieldA[i] = (A) br.ReadByte();
            }
            for (var i = 0; i < this.fieldB.Length; ++i) {
              this.fieldB[i] = (B) br.ReadInt32();
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EnumWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("fieldA");
              for (var i = 0; i < this.fieldA.Length; ++i) {
                bw.WriteByte((byte) this.fieldA[i]);
              }
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("fieldB");
              for (var i = 0; i < this.fieldB.Length; ++i) {
                bw.WriteInt32((int) this.fieldB[i]);
              }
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