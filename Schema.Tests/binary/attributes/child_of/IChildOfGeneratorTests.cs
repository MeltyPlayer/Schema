using NUnit.Framework;


namespace schema.binary.attributes;

internal class IChildOfGeneratorTests {
  [Test]
  public void TestChild() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class ChildOfWrapper : IBinaryConvertible, IChildOf<Parent> {
          public Parent Parent { get; set; }
      
          public byte Field { get; set; }
        }
      
        public partial class Parent : IBinaryConvertible {
          public ChildOfWrapper Child { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x1 (1 byte)<br/>
        ///   Child of: Parent<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (1 B, U8)<br/>
        /// </remarks>
        public partial class ChildOfWrapper {
          public const int SCHEMA_SIZE = 0x1;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class ChildOfWrapper {
          public void Read(IBinaryReader br) {
            this.Field = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ChildOfWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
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
  public void TestParent() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Parent {
          public ChildOfWrapper Child { get; set; }
        }

        public partial class ChildOfWrapper : IBinaryConvertible, IChildOf<Parent> {
          public Parent Parent { get; set; }
        
          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Child (variable, ChildOfWrapper, child)<br/>
        /// </remarks>
        public partial class Parent;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Parent {
          public void Read(IBinaryReader br) {
            this.Child.Parent = this;
            this.Child.Read(br);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Parent {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              this.Child.Parent = this;
              bw.MarkStartOfMember("Child");
              this.Child.Write(bw);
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
  public void TestChildInArray() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ChildOfWrapper : IBinaryConvertible, IChildOf<Parent> {
          public Parent Parent { get; set; }
        }

        public partial class Parent : IBinaryConvertible {
          public uint Length { get; set; }
        
          [ArrayLengthSource(nameof(Length))]
          public ChildOfWrapper[] Child { get; set; }
        }
        """,
        """
        namespace foo.bar;
        
        /// <remarks>
        ///   Size: 0x0 (0 bytes)<br/>
        ///   Child of: Parent<br/>
        ///<br/>
        ///   Offsets: (none)<br/>
        /// </remarks>
        public partial class ChildOfWrapper {
          public const int SCHEMA_SIZE = 0x0;
        }
        
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ChildOfWrapper {
          public void Read(IBinaryReader br) {
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ChildOfWrapper {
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
  public void TestParentOfArray() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Parent {
          private uint Length { get; set; }
        
          [RElementCount(nameof(Length))]
          public ChildOfWrapper[] Child { get; set; }
        }

        public partial class ChildOfWrapper : IBinaryConvertible, IChildOf<Parent> {
          public Parent Parent { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Length (4 B, U32)<br/>
        ///     - 0x04: Child (variable, ChildOfWrapper, child[])<br/>
        /// </remarks>
        public partial class Parent;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Parent {
          public void Read(IBinaryReader br) {
            this.Length = br.ReadUInt32();
            this.Child = SequencesUtil.AllocateOrReuseArray(this.Child, (int) this.Length);
            for (var i = 0; i < this.Child.Length; ++i) {
              var e = this.Child[i] ??= new ChildOfWrapper();
              e.Parent = this;
              e.Read(br);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Parent {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Length");
              bw.WriteUInt32(this.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Child");
              foreach (var e in this.Child) {
                e.Parent = this;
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

  [Test]
  public void TestNullableClassParent() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Parent : IBinaryConvertible {
          [If(IntegerType.Byte)]
          public ChildOfWrapper? Child { get; set; }
        }

        public partial class ChildOfWrapper : IBinaryConvertible, IChildOf<Parent> {
          public Parent Parent { get; set; }

          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: If (Immediate) (1 B, U8 -&gt; bool)<br/>
        ///     - 0x01: Child (variable, ChildOfWrapper, child, if Immediate)<br/>
        /// </remarks>
        public partial class Parent;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Parent {
          public void Read(IBinaryReader br) {
            {
              var b = br.ReadByte() != 0;
              if (b) {
                {
                  var value = new ChildOfWrapper();
                  value.Parent = this;
                  value.Read(br);
                  this.Child = value;
                }
              }
              else {
                this.Child = null;
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Parent {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.WriteByte((byte) (this.Child != null ? 1 : 0));
              if (this.Child != null) {
                this.Child.Parent = this;
                bw.MarkStartOfMember("Child");
                this.Child.Write(bw);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("Child");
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
  public void TestStructParent() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Parent : IBinaryConvertible {
          public ChildStruct Child { get; set; }
        }

        public partial struct ChildStruct : IBinaryConvertible, IChildOf<Parent> {
          public Parent Parent { get; set; }

          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Child (variable, ChildStruct, child)<br/>
        /// </remarks>
        public partial class Parent;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Parent {
          public void Read(IBinaryReader br) {
            {
              var value = this.Child;
              value.Parent = this;
              value.Read(br);
              this.Child = value;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Parent {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Child");
              {
                var value = this.Child;
                value.Parent = this;
                value.Write(bw);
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

  [Test]
  public void TestStructArrayParent() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Parent : IBinaryConvertible {
          [ElementCount(IntegerType.Byte)]
          public ChildStruct[] Children { get; set; }
        }

        public partial struct ChildStruct : IBinaryConvertible, IChildOf<Parent> {
          public Parent Parent { get; set; }

          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Children.Length (1 B, U8)<br/>
        ///     - 0x01: Children (variable, ChildStruct, child[])<br/>
        /// </remarks>
        public partial class Parent;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Parent {
          public void Read(IBinaryReader br) {
            {
              var c = br.ReadByte();
              this.Children = SequencesUtil.AllocateOrReuseArray(this.Children, c);
            }
            for (var i = 0; i < this.Children.Length; ++i) {
              var e = this.Children[i];
              e.Parent = this;
              e.Read(br);
              this.Children[i] = e;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Parent {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.WriteByte((byte) this.Children.Length);
              bw.MarkStartOfMember("Children");
              for (var i = 0; i < this.Children.Length; ++i) {
                var e = this.Children[i];
                e.Parent = this;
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