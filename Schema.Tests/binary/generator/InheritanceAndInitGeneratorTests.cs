using NUnit.Framework;


namespace schema.binary.text;

internal class InheritanceAndInitGeneratorTests {
  [Test]
  public void TestInitOnlyPropertiesGenerateReadNew() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryDeserializable {
          public uint Magic { get; init; } = 0x12345678;
          public byte Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Magic (4 B, U32)<br/>
        ///     - 0x04: Value (1 B, U8)<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0x5;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public static global::foo.bar.Wrapper ReadNew(IBinaryReader br) {
            uint _m_Magic = default!;
            byte _m_Value = default!;
            _m_Magic = br.ReadUInt32();
            _m_Value = br.ReadByte();
            return new global::foo.bar.Wrapper() {
              Magic = _m_Magic,
              Value = _m_Value,
            };
          }
          
          void IBinaryDeserializable.Read(IBinaryReader br) => throw new NotSupportedException("Use ReadNew(IBinaryReader) for immutable or init-only types.");
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Magic");
              bw.WriteUInt32(this.Magic);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Value");
              bw.WriteByte(this.Value);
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
  public void TestOverriddenAndInheritedMembersDeduplicated() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Derived : Base, IBinaryDeserializable {
          public override byte Header { get; protected set; }

          [RElementCount(nameof(Count))]
          public byte[] Items { get; set; }
        }

        public class Base {
          public virtual byte Header { get; protected set; }
          public byte Count { get; private set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Header (1 B, U8)<br/>
        ///     - 0x01: Count (1 B, U8)<br/>
        ///     - 0x02: Items (variable, U8[])<br/>
        /// </remarks>
        public partial class Derived;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Derived {
          public void Read(IBinaryReader br) {
            this.Header = br.ReadByte();
            this.Count = br.ReadByte();
            this.Items = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Items, this.Count);
            br.ReadBytes(this.Items);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Derived {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Header");
              bw.WriteByte(this.Header);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Count");
              bw.WriteByte(this.Count);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Items");
              bw.WriteBytes(this.Items);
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
  public void TestAttributeWithConstStringAndNamedArgument() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryDeserializable {
          private const string LEN_NAME = nameof(Count1);

          private byte Count1 { get; set; }
          private byte Count2 { get; set; }

          [RElementCount(LEN_NAME)]
          public byte[] First { get; set; }

          [RElementCount(otherMemberName: nameof(Wrapper.Count2))]
          public byte[] Second { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Count1 (1 B, U8)<br/>
        ///     - 0x01: Count2 (1 B, U8)<br/>
        ///     - 0x02: First (variable, U8[])<br/>
        ///     - (indeterminate): Second (variable, U8[])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Count1 = br.ReadByte();
            this.Count2 = br.ReadByte();
            this.First = SequencesUtil.AllocateOrReuseUnmanagedArray(this.First, this.Count1);
            br.ReadBytes(this.First);
            this.Second = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Second, this.Count2);
            br.ReadBytes(this.Second);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Count1");
              bw.WriteByte(this.Count1);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Count2");
              bw.WriteByte(this.Count2);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("First");
              bw.WriteBytes(this.First);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Second");
              bw.WriteBytes(this.Second);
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
