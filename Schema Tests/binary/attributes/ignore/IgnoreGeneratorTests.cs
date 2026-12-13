using NUnit.Framework;


namespace schema.binary.attributes;

internal class IgnoreGeneratorTests {
  [Test]
  public void TestIgnore() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class IgnoreWrapper : IBinaryConvertible {
          [Ignore]
          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x0 (0 bytes)<br/>
        ///<br/>
        ///   Offsets: (none)<br/>
        /// </remarks>
        public partial class IgnoreWrapper {
          public const int SCHEMA_SIZE = 0x0;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class IgnoreWrapper {
          public void Read(IBinaryReader br) {
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class IgnoreWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestIgnoreOnLambdaBody() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class IgnoreWrapper : IBinaryConvertible {
          [Ignore]
          public byte Field => 0;
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x0 (0 bytes)<br/>
        ///<br/>
        ///   Offsets: (none)<br/>
        /// </remarks>
        public partial class IgnoreWrapper {
          public const int SCHEMA_SIZE = 0x0;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class IgnoreWrapper {
          public void Read(IBinaryReader br) {
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class IgnoreWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestSkipFromParent() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface IParent: IBinaryConvertible {
          byte Field { get; set; }
        }

        [BinarySchema]
        public partial class IgnoreWrapper : IBinaryConvertible {
          [Ignore]
          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x0 (0 bytes)<br/>
        ///<br/>
        ///   Offsets: (none)<br/>
        /// </remarks>
        public partial class IgnoreWrapper {
          public const int SCHEMA_SIZE = 0x0;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class IgnoreWrapper {
          public void Read(IBinaryReader br) {
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class IgnoreWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}