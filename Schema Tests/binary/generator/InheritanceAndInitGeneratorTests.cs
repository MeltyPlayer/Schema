using NUnit.Framework;


namespace schema.binary.text;

internal class InheritanceAndInitGeneratorTests {
  [Test]
  public void TestInitOnlyPropertiesTreatedAsReadOnly() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          public uint Magic { get; init; } = 0x12345678;
          public byte Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Magic: 0x0<br/>
        ///     - Value: 0x4<br/>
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
          public void Read(IBinaryReader br) {
            br.AssertUInt32(this.Magic);
            this.Value = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.WriteUInt32(this.Magic);
            bw.WriteByte(this.Value);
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
        public partial class Derived : Base, IBinaryConvertible {
          public override byte Header { get; protected set; }

          [RSequenceLengthSource(nameof(Count))]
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
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Header: 0x0<br/>
        ///     - Count: 0x1<br/>
        ///     - Items: 0x2<br/>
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
            this.Items = SequencesUtil.CloneAndResizeSequence(this.Items, this.Count);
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
            bw.WriteByte(this.Header);
            bw.WriteByte(this.Count);
            bw.WriteBytes(this.Items);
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
        public partial class Wrapper : IBinaryConvertible {
          private const string LEN_NAME = nameof(Count1);

          private byte Count1 { get; set; }
          private byte Count2 { get; set; }

          [RSequenceLengthSource(LEN_NAME)]
          public byte[] First { get; set; }

          [RSequenceLengthSource(otherMemberName: nameof(Wrapper.Count2))]
          public byte[] Second { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Count1: 0x0<br/>
        ///     - Count2: 0x1<br/>
        ///     - First: 0x2<br/>
        ///     - Second: (indeterminate)<br/>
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
            this.First = SequencesUtil.CloneAndResizeSequence(this.First, this.Count1);
            br.ReadBytes(this.First);
            this.Second = SequencesUtil.CloneAndResizeSequence(this.Second, this.Count2);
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
            bw.WriteByte(this.Count1);
            bw.WriteByte(this.Count2);
            bw.WriteBytes(this.First);
            bw.WriteBytes(this.Second);
          }
        }

        """);
  }
}

