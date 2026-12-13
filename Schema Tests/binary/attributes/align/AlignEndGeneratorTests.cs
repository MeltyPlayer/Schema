using NUnit.Framework;


namespace schema.binary.attributes;

internal class AlignEndGeneratorTests {
  [Test]
  public void TestConstAlignEnd() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [AlignEnd(0x2)]
        public partial class AlignWrapper : IBinaryConvertible {
          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field: 0x0<br/>
        ///     - Align: 0x1<br/>
        /// </remarks>
        public partial class AlignWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Read(IBinaryReader br) {
            this.Field = br.ReadByte();
            br.Align(2);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteByte(this.Field);
              bw.MarkEndOfMember();
              bw.Align(2);
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestOtherAlign() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class AlignWrapper : IBinaryConvertible {
          public uint Value { get; set; }
        
          [AlignStart(nameof(Value))]
          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Value: 0x0<br/>
        ///     - Align: 0x4<br/>
        ///     - Field: (indeterminate)<br/>
        /// </remarks>
        public partial class AlignWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Read(IBinaryReader br) {
            this.Value = br.ReadUInt32();
            br.Align(this.Value);
            this.Field = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Value");
              bw.WriteUInt32(this.Value);
              bw.MarkEndOfMember();
              bw.Align(this.Value);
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
  public void TestNestedOtherAlign() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class AlignWrapper : IBinaryConvertible {
          public Wrapper Wrapper { get; set; }
        
          [AlignStart(nameof(Wrapper.Value))]
          public byte Field { get; set; }
        }

        public partial class Wrapper : IBinaryConvertible {
          public uint Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Wrapper: 0x0<br/>
        ///     - Align: (indeterminate)<br/>
        ///     - Field: (indeterminate)<br/>
        /// </remarks>
        public partial class AlignWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Read(IBinaryReader br) {
            this.Wrapper.Read(br);
            br.Align(this.Wrapper.Value);
            this.Field = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Wrapper");
              this.Wrapper.Write(bw);
              bw.MarkEndOfMember();
              bw.Align(this.Wrapper.Value);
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
  public void TestAlignWithImmediate() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class AlignWrapper : IBinaryConvertible {
          [AlignStart(0x2)]
          [ElementCount(SchemaIntegerType.UInt32)]
          public int[] Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Align: 0x0<br/>
        ///     - Field.Length: (indeterminate)<br/>
        ///     - Field: (indeterminate)<br/>
        /// </remarks>
        public partial class AlignWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;
        
        public partial class AlignWrapper {
          public void Read(IBinaryReader br) {
            br.Align(2);
            {
              var c = br.ReadUInt32();
              this.Field = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Field, (int) c);
            }
            br.ReadInt32s(this.Field);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class AlignWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.Align(2);
              bw.WriteUInt32((uint) this.Field.Length);
              bw.MarkStartOfMember("Field");
              bw.WriteInt32s(this.Field);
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
  public void TestAlignEndInsidePositionScope() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [PositionOrigin]
        [AlignEnd(0x4)]
        public partial class LocalAlignWrapper : IBinaryConvertible {
          public byte Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field: 0x0<br/>
        ///     - Align: 0x1<br/>
        /// </remarks>
        public partial class LocalAlignWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class LocalAlignWrapper {
          public void Read(IBinaryReader br) {
            br.PushPositionScope();
            this.Field = br.ReadByte();
            br.Align(4);
            br.PopPositionScope();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class LocalAlignWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.PushPositionScope();
              bw.MarkStartOfMember("Field");
              bw.WriteByte(this.Field);
              bw.MarkEndOfMember();
              bw.Align(4);
              bw.PopPositionScope();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestMemberAlignEnd() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class MemberAlignEndWrapper : IBinaryConvertible {
          public byte Alignment { get; set; }

          [AlignEnd(0x4)]
          public byte First { get; set; }

          [AlignEnd(nameof(Alignment))]
          public byte Second { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Alignment: 0x0<br/>
        ///     - First: 0x1<br/>
        ///     - Align: 0x2<br/>
        ///     - Second: (indeterminate)<br/>
        ///     - Align: (indeterminate)<br/>
        /// </remarks>
        public partial class MemberAlignEndWrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class MemberAlignEndWrapper {
          public void Read(IBinaryReader br) {
            this.Alignment = br.ReadByte();
            this.First = br.ReadByte();
            br.Align(4);
            this.Second = br.ReadByte();
            br.Align(this.Alignment);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class MemberAlignEndWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Alignment");
              bw.WriteByte(this.Alignment);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("First");
              bw.WriteByte(this.First);
              bw.MarkEndOfMember();
              bw.Align(4);
              bw.MarkStartOfMember("Second");
              bw.WriteByte(this.Second);
              bw.MarkEndOfMember();
              bw.Align(this.Alignment);
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestContainerAndSelfReferencingAlignEnd() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [AlignEnd(nameof(Alignment))]
        public partial class ContainerAlignEndModel : IBinaryConvertible {
          public int Alignment { get; set; }

          [AlignEnd(nameof(SelfAligned))]
          public uint SelfAligned { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Alignment: 0x0<br/>
        ///     - SelfAligned: 0x4<br/>
        ///     - Align: 0x8<br/>
        ///     - Align: (indeterminate)<br/>
        /// </remarks>
        public partial class ContainerAlignEndModel;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ContainerAlignEndModel {
          public void Read(IBinaryReader br) {
            this.Alignment = br.ReadInt32();
            this.SelfAligned = br.ReadUInt32();
            br.Align(this.SelfAligned);
            br.Align(checked((uint) this.Alignment));
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ContainerAlignEndModel {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Alignment");
              bw.WriteInt32(this.Alignment);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("SelfAligned");
              bw.WriteUInt32(this.SelfAligned);
              bw.MarkEndOfMember();
              bw.Align(this.SelfAligned);
              bw.Align(checked((uint) this.Alignment));
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}