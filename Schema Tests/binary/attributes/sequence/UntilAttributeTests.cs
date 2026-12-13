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
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Values");
              bw.WriteUInt16s(this.Values);
              bw.WriteUInt16(((ushort)0));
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
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Values");
              {
                Asserts.True(this.Values.Count > 0);
                var _last = this.Values[this.Values.Count - 1];
                Asserts.True(_last == ((byte)255));
              }
              bw.WriteBytes(this.Values.AsSpan());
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
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Items");
              foreach (var e in this.Items) {
                e.Write(bw);
              }
              {
                var _term = CreateEnd_();
                _term.Write(bw);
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
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Items");
              {
                Asserts.True(this.Items.Count > 0);
                var _last = this.Items[this.Items.Count - 1];
                Asserts.True(this.IsEnd_(_last));
              }
              foreach (var e in this.Items) {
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

