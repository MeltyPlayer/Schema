using NUnit.Framework;

using schema.binary.validators;

namespace schema.binary.attributes;

internal class ProvideInjectTests {
  [Test]
  public void TestContainerAndMemberProvideCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface IHasVersion {
          byte Version { get; }
        }

        [BinarySchema]
        [ProvideFromContext]
        public sealed partial class Root : IBinaryConvertible, IHasVersion {
          public byte Version { get; set; }

          [ProvideFromContext]
          public Header Header { get; } = new();

          public Middle Mid { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Header : IBinaryConvertible {
          public byte ItemCount { get; private set; }
        }

        [BinarySchema]
        public sealed partial class Middle : IBinaryConvertible {
          public Leaf Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Leaf : IBinaryConvertible {
          [InjectIntoContext]
          private IHasVersion version_ = null!;

          [InjectIntoContext]
          public Header Header { get; set; } = null!;

          [InjectIntoContext]
          public int? OptionalCallerValue { get; set; }

          [Ignore]
          private bool HasExtra => this.version_.Version >= 2;

          [RIf(nameof(HasExtra))]
          public ushort? Extra { get; set; }

          [RElementCount(nameof(Header) + "." + nameof(Header.ItemCount))]
          public byte[] Items { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Version: 0x0<br/>
        ///     - Header: 0x1<br/>
        ///     - Mid: 0x2<br/>
        /// </remarks>
        public partial class Root;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Root {
          public void Read(IBinaryReader br) {
            var _providedCount = 0;
            br.PushProvided(this);
            ++_providedCount;
            try {
              this.Version = br.ReadByte();
              this.Header.Read(br);
              if (this.Header != null) {
                br.PushProvided(this.Header);
                ++_providedCount;
              }
              this.Mid.Read(br);
            }
            finally {
              for (var _i = 0; _i < _providedCount; ++_i) {
                br.PopProvided();
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Root {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            var _providedCount = 0;
            bw.PushProvided(this);
            ++_providedCount;
            try {
              bw.MarkStartOfMember("Version");
              bw.WriteByte(this.Version);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Header");
              this.Header.Write(bw);
              bw.MarkEndOfMember();
              if (this.Header != null) {
                bw.PushProvided(this.Header);
                ++_providedCount;
              }
              bw.MarkStartOfMember("Mid");
              this.Mid.Write(bw);
              bw.MarkEndOfMember();
            }
            finally {
              for (var _i = 0; _i < _providedCount; ++_i) {
                bw.PopProvided();
              }
              bw.PopContainerScope();
            }
          }
        }

        """);

    var containers = BinarySchemaTestUtil.ParseAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface IHasVersion {
          byte Version { get; }
        }

        [BinarySchema]
        [ProvideFromContext]
        public sealed partial class Root : IBinaryConvertible, IHasVersion {
          public byte Version { get; set; }

          [ProvideFromContext]
          public Header Header { get; } = new();

          public Leaf Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Header : IBinaryConvertible {
          public byte ItemCount { get; private set; }
        }

        [BinarySchema]
        public sealed partial class Leaf : IBinaryConvertible {
          [InjectIntoContext]
          public Header Header { get; set; } = null!;

          [InjectIntoContext]
          public int? OptionalCallerValue { get; set; }

          [RElementCount(nameof(Header) + "." + nameof(Header.ItemCount))]
          public byte[] Items { get; set; } = [];
        }
        """);

    foreach (var c in containers) {
      Assert.IsEmpty(c.Diagnostics);
    }

    BinarySchemaTestUtil.AssertGenerated(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ProvideFromContext(typeof(IHasVersion))]
        public sealed partial class Exporter : IBinaryConvertible, IHasVersion {
          public byte Version { get; set; }

          [ProvideFromContext]
          [If(SchemaIntegerType.Byte)]
          public SubCfg? Cfg { get; set; }
        }

        public interface IHasVersion {
          byte Version { get; }
        }

        [BinarySchema]
        public sealed partial class SubCfg : IBinaryConvertible {
          [InjectIntoContext]
          public Exporter? ParentExporter { get; set; }
          public byte Val { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Version: 0x0<br/>
        ///     - If (Immediate): 0x1<br/>
        ///     - Cfg: 0x2<br/>
        /// </remarks>
        public partial class Exporter;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Exporter {
          public void Read(IBinaryReader br) {
            var _providedCount = 0;
            br.PushProvided(this, typeof(global::foo.bar.IHasVersion));
            ++_providedCount;
            try {
              this.Version = br.ReadByte();
              {
                var b = br.ReadByte() != 0;
                if (b) {
                  this.Cfg = br.ReadNew<SubCfg>();
                }
                else {
                  this.Cfg = null;
                }
              }
              if (this.Cfg != null) {
                br.PushProvided(this.Cfg);
                ++_providedCount;
              }
            }
            finally {
              for (var _i = 0; _i < _providedCount; ++_i) {
                br.PopProvided();
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Exporter {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            var _providedCount = 0;
            bw.PushProvided(this, typeof(global::foo.bar.IHasVersion));
            ++_providedCount;
            try {
              bw.MarkStartOfMember("Version");
              bw.WriteByte(this.Version);
              bw.MarkEndOfMember();
              bw.WriteByte((byte) (this.Cfg != null ? 1 : 0));
              if (this.Cfg != null) {
                bw.MarkStartOfMember("Cfg");
                this.Cfg.Write(bw);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("Cfg");
                bw.MarkEndOfMember();
              }
              if (this.Cfg != null) {
                bw.PushProvided(this.Cfg);
                ++_providedCount;
              }
            }
            finally {
              for (var _i = 0; _i < _providedCount; ++_i) {
                bw.PopProvided();
              }
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestProvideAndInjectGraphDiagnostics() {
    // Missing [ProvideFromContext] reported on root container (and crosses [PositionOrigin] cleanly when present).
    var missingProvider = BinarySchemaTestUtil.ParseAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnprovidedRoot : IBinaryConvertible {
          [PositionOrigin]
          public Mid Middle { get; } = new();
        }

        [BinarySchema]
        [PositionOrigin]
        public sealed partial class Mid : IBinaryConvertible {
          public Consumer Leaf { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Consumer : IBinaryConvertible {
          [InjectIntoContext]
          public string Config { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        missingProvider[0].Diagnostics,
        ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor);

    // Crossing [PositionOrigin] WITH [ProvideFromContext] on Root succeeds with 0 diagnostics.
    var validAcrossPositionScope = BinarySchemaTestUtil.ParseAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ValidRoot : IBinaryConvertible {
          [Ignore]
          [ProvideFromContext]
          public string Config => "ok";

          public Mid Middle { get; } = new();
        }

        [BinarySchema]
        [PositionOrigin]
        public sealed partial class Mid : IBinaryConvertible {
          public Consumer Leaf { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Consumer : IBinaryConvertible {
          [InjectIntoContext]
          public string Config { get; set; } = "";
        }
        """);
    foreach (var c in validAcrossPositionScope) {
      Assert.IsEmpty(c.Diagnostics);
    }

    // Member [ProvideFromContext] declared AFTER Consumer fails graph validation.
    var wrongOrder = BinarySchemaTestUtil.ParseAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadOrderRoot : IBinaryConvertible {
          public Consumer ChildBefore { get; } = new();

          [Ignore]
          [ProvideFromContext]
          public string Config => "too_late";
        }

        [BinarySchema]
        public sealed partial class Consumer : IBinaryConvertible {
          [InjectIntoContext]
          public string Config { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        wrongOrder[0].Diagnostics,
        ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestProvideAndInjectMemberValidatorDiagnostics() {
    var structProvide = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ProvideFromContext]
        public partial struct BadStruct : IBinaryConvertible {
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structProvide.Diagnostics,
        ProvideValidator.PROVIDE_CANNOT_BE_ON_READABLE_STRUCT_RULE.DiagnosticDescriptor);

    var badExport = BinarySchemaTestUtil.ParseFirst(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ProvideFromContext(typeof(IDisposable))]
        public sealed partial class BadExport : IBinaryConvertible {
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badExport.Diagnostics,
        ProvideValidator.PROVIDE_EXPORTED_TYPE_NOT_ASSIGNABLE_RULE.DiagnosticDescriptor);

    var provideWithSection = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("Data")]
        public sealed partial class BadSectionProvide : IBinaryConvertible {
          [ProvideFromContext]
          [WDeferWithin("Data")]
          public int Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        provideWithSection.Diagnostics,
        ProvideValidator.PROVIDE_CANNOT_BE_COMBINED_WITH_ADD_TO_SECTION_RULE.DiagnosticDescriptor);

    var readonlyInject = BinarySchemaTestUtil.ParseAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ProvideFromContext]
        public sealed partial class Holder : IBinaryConvertible {
          public BadInject Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class BadInject : IBinaryConvertible {
          [InjectIntoContext]
          public Holder Parent { get; } = null!;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        readonlyInject[1].Diagnostics,
        InjectValidator.INJECT_MEMBER_MUST_BE_MUTABLE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestRecursiveTreeUnderProvidingRootAndSelfProvidedMethodHaveNoErrors() {
    var treeParsed = BinarySchemaTestUtil.ParseAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class TreeRoot : IBinaryConvertible {
          [ProvideFromContext]
          public byte Version { get; set; }

          public TreeNode? RootNode { get; set; }
        }

        [BinarySchema]
        public sealed partial class TreeNode : IBinaryConvertible {
          [InjectIntoContext]
          public byte Version { get; set; }

          [WElementCountOf(nameof(Children))]
          private byte childCount_;

          [RElementCount(nameof(childCount_))]
          public TreeNode[] Children { get; set; } = [];
        }
        """);
    foreach (var c in treeParsed) {
      Assert.IsEmpty(c.Diagnostics);
    }

    var selfProvided = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface IHasVersion {
          byte Version { get; }
        }

        [BinarySchema]
        [ProvideFromContext(typeof(IHasVersion))]
        public sealed partial class SelfProvider : IBinaryConvertible, IHasVersion {
          public byte Version { get; set; }

          [RLogic]
          private void OnRead(IBinaryReader br) {
            _ = br.GetProvided<IHasVersion>().Version;
          }
        }
        """);
    foreach (var c in selfProvided) {
      Assert.IsEmpty(c.Diagnostics);
    }
  }
}

