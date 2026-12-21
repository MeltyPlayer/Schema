using NUnit.Framework;

namespace schema.binary.text;

internal class TupleGeneratorTests {
  [Test]
  public void TestStandaloneAndSequenceTupleCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class TupleHost : IBinaryConvertible {
          public (int Count, uint Offset) Pair { get; set; }
          public (int @ref, Vector2 Pos) KeywordAndVec { get; set; }

          [WElementCountOf(nameof(Items))]
          public byte Count { get; private set; }

          [RElementCount(nameof(Count))]
          public (ushort A, ushort B)[] Items { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x15 / 21 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Pair (8 B, (I32 Count, U32 Offset))<br/>
        ///     - 0x08: KeywordAndVec (12 B, (I32 ref, Vector2 Pos))<br/>
        ///     - 0x14: Count (1 B, U8, count -&gt; Items)<br/>
        ///     - 0x15: Items (variable, (U16 A, U16 B)[])<br/>
        /// </remarks>
        public partial class TupleHost;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class TupleHost {
          public void Read(IBinaryReader br) {
            {
              var _t0 = br.ReadInt32();
              var _t1 = br.ReadUInt32();
              this.Pair = (_t0, _t1);
            }
            {
              var _t0 = br.ReadInt32();
              var _t1 = br.ReadVector2();
              this.KeywordAndVec = (_t0, _t1);
            }
            this.Count = br.ReadByte();
            this.Items = SequencesUtil.AllocateOrReuseArray(this.Items, this.Count);
            for (var i = 0; i < this.Items.Length; ++i) {
              var _t0 = br.ReadUInt16();
              var _t1 = br.ReadUInt16();
              this.Items[i] = (_t0, _t1);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class TupleHost {
          public void Write(IBinaryWriter bw) {
            {
              var _tv = this.Pair;
              bw.WriteInt32(_tv.Count);
              bw.WriteUInt32(_tv.Offset);
            }
            {
              var _tv = this.KeywordAndVec;
              bw.WriteInt32(_tv.@ref);
              bw.WriteVector2(_tv.Pos);
            }
            bw.WriteByte((byte) Items.Length);
            foreach (var e in this.Items) {
              {
                var _tv = e;
                bw.WriteUInt16(_tv.A);
                bw.WriteUInt16(_tv.B);
              }
            }
          }
        }

        """);
  }
}

