using NUnit.Framework;


namespace schema.binary.attributes;

internal class SizeOfMemberGeneratorTests {
  [Test]
  public void TestSizeOfInStructure() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SizeWrapper : IBinaryConvertible {
          [WSizeOfMember(nameof(Foo)]
          public uint FooSize { get; set; }
        
          public byte Foo;
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: FooSize (4 B, U32, size -&gt; Foo)<br/>
        ///     - 0x04: Foo (1 B, U8)<br/>
        /// </remarks>
        public partial class SizeWrapper {
          public const int SCHEMA_SIZE = 0x5;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SizeWrapper {
          public void Read(IBinaryReader br) {
            this.FooSize = br.ReadUInt32();
            this.Foo = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SizeWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("FooSize");
              bw.WriteSizeOfMemberRelativeToScope(IntegerType.UInt32, "Foo");
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Foo");
              bw.WriteByte(this.Foo);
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
  public void TestSizeOfThroughChild() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SizeWrapper : IBinaryConvertible {
          [WSizeOfMember(nameof(Foo.Bar)]
          public uint FooBarSize { get; set; }
        
          public Child Foo;
        }

        [BinarySchema]
        public partial class Child : IBinaryConvertible {
          public byte Bar;
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: FooBarSize (4 B, U32, size -&gt; Foo.Bar)<br/>
        ///     - 0x04: Foo (1 B, Child)<br/>
        /// </remarks>
        public partial class SizeWrapper {
          public const int SCHEMA_SIZE = 0x5;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SizeWrapper {
          public void Read(IBinaryReader br) {
            this.FooBarSize = br.ReadUInt32();
            this.Foo.Read(br);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SizeWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("FooBarSize");
              bw.WriteSizeOfMemberRelativeToScope(IntegerType.UInt32, "Foo.Bar");
              bw.MarkEndOfMember();
              bw.MarkStartOfTrackedMember("Foo");
              this.Foo.Write(bw);
              bw.MarkEndOfTrackedMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestSizeOfThroughParent() {
    BinarySchemaTestUtil.AssertGeneratedForAll(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class SizeWrapper : IChildOf<ParentImpl>, IBinaryConvertible {
          public ParentImpl Parent;
      
          [WSizeOfMember(nameof(Parent.Foo)]
          public uint FooSize { get; set; }
        }
      
        [BinarySchema]
        public partial class ParentImpl : IBinaryConvertible {
          public SizeWrapper Child;
      
          public byte Foo;
        }
        """,
        // Size Wrapper                                           
        ("""
         using System;
         using schema.binary;

         namespace foo.bar;
         
         public partial class SizeWrapper {
           public void Read(IBinaryReader br) {
             this.FooSize = br.ReadUInt32();
           }
         }

         """,
         """
         using System;
         using schema.binary;

         namespace foo.bar;

         public partial class SizeWrapper {
           public void Write(IBinaryWriter bw) {
             bw.PushTrackedContainerScope();
             try {
               bw.MarkStartOfMember("FooSize");
               bw.WriteSizeOfMemberRelativeToScope(IntegerType.UInt32, "Foo", 1);
               bw.MarkEndOfMember();
             }
             finally {
               bw.PopContainerScope();
             }
           }
         }

         """),
        // Parent Impl
        ("""
         using System;
         using schema.binary;

         namespace foo.bar;
         
         public partial class ParentImpl {
           public void Read(IBinaryReader br) {
             this.Child.Parent = this;
             this.Child.Read(br);
             this.Foo = br.ReadByte();
           }
         }

         """,
         """
         using System;
         using schema.binary;

         namespace foo.bar;
         
         public partial class ParentImpl {
           public void Write(IBinaryWriter bw) {
             bw.PushTrackedContainerScope();
             try {
               this.Child.Parent = this;
               bw.MarkStartOfMember("Child");
               this.Child.Write(bw);
               bw.MarkEndOfMember();
               bw.MarkStartOfMember("Foo");
               bw.WriteByte(this.Foo);
               bw.MarkEndOfMember();
             }
             finally {
               bw.PopContainerScope();
             }
           }
         }

         """));
  }
}

