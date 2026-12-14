using NUnit.Framework;


namespace schema.binary.text;

internal class ContainerTypeTests {
  [Test]
  [TestCase("struct")]
  [TestCase("class")]
  [TestCase("record")]
  [TestCase("record struct")]
  public void TestEachType(string containerType) {
    BinarySchemaTestUtil.AssertGenerated(
        $$"""

          using schema.binary;
          using schema.binary.attributes;

          namespace foo.bar;

          [BinarySchema]
          public partial {{containerType}} Wrapper {
            public int Field { get; set; }
          }
          """,
        $$"""
          namespace foo.bar;

          /// <remarks>
          ///   Size: 0x4 (4 bytes)<br/>
          ///<br/>
          ///   Offsets:<br/>
          ///     - 0x00: Field (4 B, I32)<br/>
          /// </remarks>
          public partial {{containerType}} Wrapper {
            public const int SCHEMA_SIZE = 0x4;
          }

          """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial {{containerType}} Wrapper {
            public void Read(IBinaryReader br) {
              this.Field = br.ReadInt32();
            }
          }

          """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial {{containerType}} Wrapper {
            public void Write(IBinaryWriter bw) {
              bw.PushContainerScope();
              try {
                bw.MarkStartOfMember("Field");
                bw.WriteInt32(this.Field);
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
  public void TestMutualSequenceRecursion() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class NodeA : IBinaryConvertible {
          public int Value { get; set; }
          public readonly NodeB[] Children = new NodeB[1];
        }

        [BinarySchema]
        public partial class NodeB : IBinaryConvertible {
          public readonly NodeA[] BackRefs = new NodeA[1];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Value (4 B, I32)<br/>
        ///     - 0x04: Children (variable, NodeB[])<br/>
        /// </remarks>
        public partial class NodeA;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class NodeA {
          public void Read(IBinaryReader br) {
            this.Value = br.ReadInt32();
            foreach (var e in this.Children) {
              e.Read(br);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class NodeA {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Value");
              bw.WriteInt32(this.Value);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Children");
              foreach (var e in this.Children) {
                e.Write(bw);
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