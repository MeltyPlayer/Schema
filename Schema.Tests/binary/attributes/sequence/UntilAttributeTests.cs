using NUnit.Framework;

namespace schema.binary.attributes;

internal class UntilAttributeTests {
  [Test]
  public void TestConstSentinelExclusive() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [UntilSentinel(0)]
          public ushort[] Values { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Values (variable, U16[])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            {
              var temp = new List<ushort>();
              while (true) {
                var e = br.ReadUInt16();
                if (e == ((ushort)0)) {
                  break;
                }
                temp.Add(e);
              }
              this.Values = temp.ToArray();
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.WriteUInt16s(this.Values);
            bw.WriteUInt16(((ushort)0));
          }
        }

        """);
  }

  [Test]
  public void TestConstSentinelInclusiveList() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [UntilSentinel((byte)0xFF, IncludeTerminator = true)]
          public List<byte> Values { get; } = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Values (variable, U8[])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            {
              this.Values.Clear();
              while (true) {
                var e = br.ReadByte();
                this.Values.Add(e);
                if (e == ((byte)255)) {
                  break;
                }
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.asserts;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            {
              Asserts.True(this.Values.Count > 0);
              var _last = this.Values[this.Values.Count - 1];
              Asserts.True(_last == ((byte)255));
            }
            bw.WriteBytes(this.Values.AsSpan());
          }
        }

        """);
  }

  [Test]
  public void TestPredicateWithTerminatorMethod() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          private static bool IsEnd_(Item item) => item.Kind == 0xFF;
          private static Item CreateEnd_() => new() { Kind = 0xFF };

          [UntilPredicate(nameof(IsEnd_), Terminator = nameof(CreateEnd_))]
          public Item[] Items { get; set; }
        }

        [BinarySchema]
        public partial class Item : IBinaryConvertible {
          public byte Kind { get; set; }
          public ushort Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Items (variable, Item[])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            {
              var temp = new List<Item>();
              while (true) {
                var e = new Item();
                e.Read(br);
                if (IsEnd_(e)) {
                  break;
                }
                temp.Add(e);
              }
              this.Items = temp.ToArray();
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            foreach (var e in this.Items) {
              e.Write(bw);
            }
            {
              var _term = CreateEnd_();
              _term.Write(bw);
            }
          }
        }

        """);
  }

  [Test]
  public void TestPredicateInclusiveContainer() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          private bool IsEnd_(Item item) => item.Kind == 0;

          [UntilPredicate(nameof(IsEnd_), IncludeTerminator = true)]
          public List<Item> Items { get; } = new();
        }

        [BinarySchema]
        public partial class Item : IBinaryConvertible {
          public int Kind { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Items (variable, Item[])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            {
              this.Items.Clear();
              while (true) {
                var e = new Item();
                e.Read(br);
                this.Items.Add(e);
                if (this.IsEnd_(e)) {
                  break;
                }
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.asserts;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            {
              Asserts.True(this.Items.Count > 0);
              var _last = this.Items[this.Items.Count - 1];
              Asserts.True(this.IsEnd_(_last));
            }
            foreach (var e in this.Items) {
              e.Write(bw);
            }
          }
        }

        """);
  }

  [Test]
  public void TestUntilSentinelFirstMemberOnlyCodegenAndDiagnostics() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class WeightHost : IBinaryConvertible {
          [UntilSentinel(0u, FirstMemberOnly = true)]
          public List<WeightEntry> Weights { get; } = [];
        }

        [BinarySchema]
        [Endianness(Endianness.LittleEndian)]
        public partial class WeightEntry : IBinaryConvertible {
          public uint JObjOffset { get; set; }
          public float Weight { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Weights (variable, WeightEntry[])<br/>
        /// </remarks>
        public partial class WeightHost;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class WeightHost {
          public void Read(IBinaryReader br) {
            {
              this.Weights.Clear();
              while (true) {
                var _elemStart = br.Position;
                br.PushMemberEndianness(Endianness.LittleEndian);
                var _first = br.ReadUInt32();
                br.PopEndianness();
                if (_first == ((uint)0U)) {
                  break;
                }
                br.Position = _elemStart;
                var e = new WeightEntry();
                e.Read(br);
                this.Weights.Add(e);
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class WeightHost {
          public void Write(IBinaryWriter bw) {
            foreach (var e in this.Weights) {
              e.Write(bw);
            }
            bw.PushMemberEndianness(Endianness.LittleEndian);
            bw.WriteUInt32(((uint)0U));
            bw.PopEndianness();
          }
        }

        """);

    var diags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public class PlainType : IBinaryConvertible {
          public uint Id { get; set; }
          public void Read(IBinaryReader br) => this.Id = br.ReadUInt32();
          public void Write(IBinaryWriter bw) => bw.WriteUInt32(this.Id);
        }

        [BinarySchema]
        public partial class BadFirstMemberElement : IBinaryConvertible {
          [RIf(IfSourceType.ImmediateValue)]
          public byte? Flagged { get; set; }
        }

        [BinarySchema]
        public partial class HostWithErrors : IBinaryConvertible {
          [UntilSentinel(0u, IncludeTerminator = true, FirstMemberOnly = true)]
          public List<WeightEntryOk> Conflict { get; } = [];

          [UntilSentinel(0u, FirstMemberOnly = true)]
          public List<PlainType> NonSchema { get; } = [];

          [UntilSentinel((byte) 0, FirstMemberOnly = true)]
          public List<BadFirstMemberElement> BadFirst { get; } = [];
        }

        [BinarySchema]
        public partial class WeightEntryOk : IBinaryConvertible {
          public uint Id { get; set; }
          public float Weight { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        diags,
        schema.binary.validators.UntilValidator.UNTIL_FIRST_MEMBER_ONLY_INCLUDE_TERMINATOR_CONFLICT_RULE.DiagnosticDescriptor,
        schema.binary.validators.UntilValidator.UNTIL_FIRST_MEMBER_ONLY_INCOMPATIBLE_ELEMENT_RULE.DiagnosticDescriptor,
        schema.binary.validators.UntilValidator.UNTIL_FIRST_MEMBER_ONLY_INCOMPATIBLE_ELEMENT_RULE.DiagnosticDescriptor);
  }
}

