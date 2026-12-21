using NUnit.Framework;


namespace schema.binary.attributes;

internal class WPointerToOrNullGeneratorTests {
  [Test]
  public void TestPointerToInStructure() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class SizeWrapper : IBinarySerializable {
          [WPointerToOrNull(nameof(Foo), 123)]
          public uint FooOffset { get; set; }
      
          public byte? Foo;
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: FooOffset (4 B, U32, pointer -&gt; Foo)<br/>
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
            this.FooOffset = br.ReadUInt32();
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
              bw.MarkStartOfMember("FooOffset");
              if (this.Foo == null) {
                bw.WriteUInt32((uint) (123L));
              }
              else {
                bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, "Foo");
              }
              bw.MarkEndOfMember();
              if (this.Foo != null) {
                bw.MarkStartOfMember("Foo");
                bw.WriteByte(this.Foo.Value);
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
  public void TestPointerToThroughChild() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SizeWrapper : IBinarySerializable {
          [WPointerToOrNull(nameof(Foo.Bar))]
          public uint FooBarOffset { get; set; }
        
          public Child Foo;
        }

        [BinarySchema]
        public partial class Child : IBinarySerializable {
          public byte? Bar;
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: FooBarOffset (4 B, U32, pointer -&gt; Foo.Bar)<br/>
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
            this.FooBarOffset = br.ReadUInt32();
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
              bw.MarkStartOfMember("FooBarOffset");
              if (this.Foo.Bar == null) {
                bw.WriteUInt32((uint) (0L));
              }
              else {
                bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, "Foo.Bar");
              }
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
  public void TestPointerToThroughParent() {
    BinarySchemaTestUtil.AssertGeneratedForAll(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SizeWrapper : IChildOf<ParentImpl>, IBinarySerializable {
          public ParentImpl Parent;
        
          [WPointerToOrNull(nameof(Parent.Foo))]
          public uint FooOffset { get; set; }
        }

        [BinarySchema]
        public partial class ParentImpl : IBinarySerializable {
          public SizeWrapper Child;
        
          public byte? Foo;
        }
        """,
        // Size Wrapper                                           
        ("""
         using System;
         using schema.binary;

         namespace foo.bar;

         public partial class SizeWrapper {
           public void Read(IBinaryReader br) {
             this.FooOffset = br.ReadUInt32();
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
               bw.MarkStartOfMember("FooOffset");
               if (this.Parent.Foo == null) {
                 bw.WriteUInt32((uint) (0L));
               }
               else {
                 bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, "Foo", 1);
               }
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
               if (this.Foo != null) {
                 bw.MarkStartOfMember("Foo");
                 bw.WriteByte(this.Foo.Value);
                 bw.MarkEndOfMember();
               }
             }
             finally {
               bw.PopContainerScope();
             }
           }
         }

         """));
  }
}