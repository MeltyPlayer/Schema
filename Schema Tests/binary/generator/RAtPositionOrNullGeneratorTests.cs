using NUnit.Framework;


namespace schema.binary.text;

internal class RAtPositionOrNullGeneratorTests {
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
        
          [RAtPositionOrNull(nameof(Offset))]
          public byte Primitive { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Offset: 0x0<br/>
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
            if (this.Offset != 0) {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              this.Primitive = br.ReadByte();
              br.Position = tempLocation;
            }
            else {
              this.Primitive = default;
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
      
          [RAtPositionOrNull(nameof(Offset))]
          public A Class { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Offset: 0x0<br/>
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
            if (this.Offset != 0) {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              this.Class.Read(br);
              br.Position = tempLocation;
            }
            else {
              this.Class = default;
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
        
          [RAtPositionOrNull(nameof(Offset))]
          public A Struct { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Offset: 0x0<br/>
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
            if (this.Offset != 0) {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              {
                var value = this.Struct;
                value.Read(br);
                this.Struct = value;
              }
              br.Position = tempLocation;
            }
            else {
              this.Struct = default;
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
        
          [RAtPositionOrNull(nameof(Offset))]
          [SequenceLength((uint) 3)]
          public byte[] Array { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Offset: 0x0<br/>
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
            if (this.Offset != 0) {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              this.Array = SequencesUtil.CloneAndResizeSequence(this.Array, 3);
              br.ReadBytes(this.Array);
              br.Position = tempLocation;
            }
            else {
              this.Array = SequencesUtil.CloneAndResizeSequence(this.Array, 0);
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
        
          [RAtPositionOrNull(nameof(Offset))]
          [SequenceLength(SchemaIntegerType.UInt32)]
          public byte[] ImmediateArray { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Offset: 0x0<br/>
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
            if (this.Offset != 0) {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              {
                var c = br.ReadUInt32();
                this.ImmediateArray = SequencesUtil.CloneAndResizeSequence(this.ImmediateArray, (int) c);
              }
              br.ReadBytes(this.ImmediateArray);
              br.Position = tempLocation;
            }
            else {
              this.ImmediateArray = SequencesUtil.CloneAndResizeSequence(this.ImmediateArray, 0);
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
  public void TestOffsetFromParent() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OffsetWrapper : IBinaryDeserializable, IChildOf<Parent> {
          public Parent Parent { get; set; }
        
          [RAtPositionOrNull(nameof(Parent.Offset))]
          public byte? Field { get; set; }
        }

        public partial class Parent : IBinaryDeserializable {
          public uint Offset { get; set; }
        
          public OffsetWrapper Child { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x0<br/>
        ///<br/>
        ///   Offsets: (none)<br/>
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
            if (this.Parent.Offset != 0) {
              var tempLocation = br.Position;
              br.Position = this.Parent.Offset;
              this.Field = br.ReadByte();
              br.Position = tempLocation;
            }
            else {
              this.Field = null;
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
              if (this.Field != null) {
                bw.MarkStartOfMember("Field");
                bw.WriteByte(this.Field.Value);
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
  public void TestNegativeNullValueOnUint() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OffsetWrapper : IBinaryConvertible {
          [WPointerToOrNull(nameof(Value), -1)]
          public uint Offset { get; private set; }

          [RAtPositionOrNull(nameof(Offset), -1)]
          public byte? Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Offset: 0x0<br/>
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
            if (this.Offset != unchecked((uint) (-1L))) {
              var tempLocation = br.Position;
              br.Position = this.Offset;
              this.Value = br.ReadByte();
              br.Position = tempLocation;
            }
            else {
              this.Value = null;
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
              if (this.Value == null) {
                bw.WriteUInt32(unchecked((uint) (-1L)));
              }
              else {
                bw.WritePointerToMemberRelativeToScope(SchemaIntegerType.UInt32, "Value");
              }
              bw.MarkEndOfMember();
              if (this.Value != null) {
                bw.MarkStartOfMember("Value");
                bw.WriteByte(this.Value.Value);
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
}