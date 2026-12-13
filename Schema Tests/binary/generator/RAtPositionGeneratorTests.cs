using NUnit.Framework;


namespace schema.binary.text;

internal class RAtPositionGeneratorTests {
  [Test]
  public void TestPrimitiveAtOffset() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OffsetWrapper : IBinaryDeserializable {
          public uint Offset { get; set; }
        
          [RAtPointer(nameof(Offset))]
          public byte Primitive { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Offset (4 B, U32)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Primitive: @Offset (1 B, U8)<br/>
        /// </remarks>
        public partial class OffsetWrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Read(IBinaryReader br) {
            this.Offset = br.ReadUInt32();
            {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              this.Primitive = br.ReadByte();
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Offset");
              bw.WriteUInt32(this.Offset);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Primitive");
              bw.WriteByte(this.Primitive);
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
  public void TestClassAtOffset() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class A : IBinaryConvertible;
      
        [BinarySchema]
        public partial class OffsetWrapper : IBinaryDeserializable {
          public uint Offset { get; set; }
      
          [RAtPointer(nameof(Offset))]
          public A Class { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Offset (4 B, U32)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Class: @Offset (variable, A)<br/>
        /// </remarks>
        public partial class OffsetWrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Read(IBinaryReader br) {
            this.Offset = br.ReadUInt32();
            {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              this.Class.Read(br);
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Offset");
              bw.WriteUInt32(this.Offset);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Class");
              this.Class.Write(bw);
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
  public void TestStructAtOffset() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial struct A : IBinaryConvertible;

        [BinarySchema]
        public partial class OffsetWrapper : IBinaryDeserializable {
          public uint Offset { get; set; }
        
          [RAtPointer(nameof(Offset))]
          public A Struct { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Offset (4 B, U32)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Struct: @Offset (variable, A)<br/>
        /// </remarks>
        public partial class OffsetWrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Read(IBinaryReader br) {
            this.Offset = br.ReadUInt32();
            {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              {
                var value = this.Struct;
                value.Read(br);
                this.Struct = value;
              }
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Offset");
              bw.WriteUInt32(this.Offset);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Struct");
              this.Struct.Write(bw);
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
  public void TestArrayAtOffset() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OffsetWrapper : IBinaryDeserializable {
          public uint Offset { get; set; }
        
          [RAtPointer(nameof(Offset))]
          [ElementCount((uint) 3)]
          public byte[] Array { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Offset (4 B, U32)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Array: @Offset (3 B, U8[3])<br/>
        /// </remarks>
        public partial class OffsetWrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;
        
        public partial class OffsetWrapper {
          public void Read(IBinaryReader br) {
            this.Offset = br.ReadUInt32();
            {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              this.Array = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Array, 3);
              br.ReadBytes(this.Array);
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Offset");
              bw.WriteUInt32(this.Offset);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Array");
              bw.WriteBytes(this.Array);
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
  public void TestImmediateArrayAtOffset() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OffsetWrapper : IBinaryDeserializable {
          public uint Offset { get; set; }
        
          [RAtPointer(nameof(Offset))]
          [ElementCount(IntegerType.UInt32)]
          public byte[] ImmediateArray { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Offset (4 B, U32)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - ImmediateArray: @Offset (variable, U8[])<br/>
        /// </remarks>
        public partial class OffsetWrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Read(IBinaryReader br) {
            this.Offset = br.ReadUInt32();
            {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              {
                var c = br.ReadUInt32();
                this.ImmediateArray = SequencesUtil.AllocateOrReuseUnmanagedArray(this.ImmediateArray, (int) c);
              }
              br.ReadBytes(this.ImmediateArray);
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Offset");
              bw.WriteUInt32(this.Offset);
              bw.MarkEndOfMember();
              bw.WriteUInt32((uint) this.ImmediateArray.Length);
              bw.MarkStartOfMember("ImmediateArray");
              bw.WriteBytes(this.ImmediateArray);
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
  public void TestArrayUntilEndOfStreamAtOffset() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OffsetWrapper : IBinaryDeserializable {
          public uint Offset { get; set; }
        
          [RAtPointer(nameof(Offset))]
          [RUntilEof]
          public byte[] EndOfStreamArray { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Offset (4 B, U32)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - EndOfStreamArray: @Offset (variable, U8[])<br/>
        /// </remarks>
        public partial class OffsetWrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Read(IBinaryReader br) {
            this.Offset = br.ReadUInt32();
            {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              this.EndOfStreamArray = br.ReadBytes(br.Length - br.Position);
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Offset");
              bw.WriteUInt32(this.Offset);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("EndOfStreamArray");
              bw.WriteBytes(this.EndOfStreamArray);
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
  public void TestOffsetFromParent() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OffsetWrapper : IBinaryDeserializable, IChildOf<Parent> {
          public Parent Parent { get; set; }
        
          [RAtPointer(nameof(Parent.Offset))]
          public byte Field { get; set; }
        }

        public partial class Parent : IBinaryDeserializable {
          public uint Offset { get; set; }
        
          public OffsetWrapper Child { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x0 (0 bytes)<br/>
        ///   Child of: Parent<br/>
        ///<br/>
        ///   Offsets: (none)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Field: @Parent.Offset (1 B, U8)<br/>
        /// </remarks>
        public partial class OffsetWrapper {
          public const int SCHEMA_SIZE = 0x0;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
          public void Read(IBinaryReader br) {
            {
              var tempLocation = br.Position;
              br.Position = this.Parent.Offset;
              this.Field = br.ReadByte();
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OffsetWrapper {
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
  public void TestPrimitiveAtConstantOffset() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ConstantOffsetWrapper : IBinaryDeserializable {
          public uint Header { get; set; }

          [RAtPointer(0x18)]
          public int Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Header (4 B, U32)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Value: @0x18 (4 B, I32)<br/>
        /// </remarks>
        public partial class ConstantOffsetWrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ConstantOffsetWrapper {
          public void Read(IBinaryReader br) {
            this.Header = br.ReadUInt32();
            {
              var tempLocation = br.Position;
              br.Position = 24;
              this.Value = br.ReadInt32();
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ConstantOffsetWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Header");
              bw.WriteUInt32(this.Header);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Value");
              bw.WriteInt32(this.Value);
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