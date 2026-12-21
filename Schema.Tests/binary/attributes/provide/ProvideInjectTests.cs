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
        [ProvideToContext]
        public sealed partial class Root : IBinaryConvertible, IHasVersion {
          public byte Version { get; set; }

          [ProvideToContext]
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
          [InjectFromContext]
          private IHasVersion version_ = null!;

          [InjectFromContext]
          public Header Header { get; set; } = null!;

          [InjectFromContext]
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
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///   Provides: Root<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Version (1 B, U8)<br/>
        ///     - 0x01: Header (1 B, Header, provides)<br/>
        ///     - 0x02: Mid (variable, Middle)<br/>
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
            var _providedCount = 0;
            bw.PushProvided(this);
            ++_providedCount;
            try {
              bw.WriteByte(this.Version);
              this.Header.Write(bw);
              if (this.Header != null) {
                bw.PushProvided(this.Header);
                ++_providedCount;
              }
              this.Mid.Write(bw);
            }
            finally {
              for (var _i = 0; _i < _providedCount; ++_i) {
                bw.PopProvided();
              }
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
        [ProvideToContext]
        public sealed partial class Root : IBinaryConvertible, IHasVersion {
          public byte Version { get; set; }

          [ProvideToContext]
          public Header Header { get; } = new();

          public Leaf Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Header : IBinaryConvertible {
          public byte ItemCount { get; private set; }
        }

        [BinarySchema]
        public sealed partial class Leaf : IBinaryConvertible {
          [InjectFromContext]
          public Header Header { get; set; } = null!;

          [InjectFromContext]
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
        [ProvideToContext(typeof(IHasVersion))]
        public sealed partial class Exporter : IBinaryConvertible, IHasVersion {
          public byte Version { get; set; }

          [ProvideToContext]
          [If(IntegerType.Byte)]
          public SubCfg? Cfg { get; set; }
        }

        public interface IHasVersion {
          byte Version { get; }
        }

        [BinarySchema]
        public sealed partial class SubCfg : IBinaryConvertible {
          [InjectFromContext]
          public Exporter? ParentExporter { get; set; }
          public byte Val { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///   Provides: IHasVersion<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Version (1 B, U8)<br/>
        ///     - 0x01: If (Immediate) (1 B, U8 -&gt; bool)<br/>
        ///     - 0x02: Cfg (variable, SubCfg, provides, if Immediate)<br/>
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
            var _providedCount = 0;
            bw.PushProvided(this, typeof(global::foo.bar.IHasVersion));
            ++_providedCount;
            try {
              bw.WriteByte(this.Version);
              bw.WriteByte((byte) (this.Cfg != null ? 1 : 0));
              if (this.Cfg != null) {
                this.Cfg.Write(bw);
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
            }
          }
        }

        """);
  }

  [Test]
  public void TestProvideAndInjectGraphDiagnostics() {
    // Missing [ProvideToContext] reported on root container (and crosses [BasePositionScope] cleanly when present).
    var missingProvider = BinarySchemaTestUtil.ParseAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnprovidedRoot : IBinaryConvertible {
          [BasePositionScope]
          public Mid Middle { get; } = new();
        }

        [BinarySchema]
        [BasePositionScope]
        public sealed partial class Mid : IBinaryConvertible {
          public Consumer Leaf { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Consumer : IBinaryConvertible {
          [InjectFromContext]
          public string Config { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        missingProvider[0].Diagnostics,
        ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor);

    // Crossing [BasePositionScope] WITH [ProvideToContext] on Root succeeds with 0 diagnostics.
    var validAcrossPositionScope = BinarySchemaTestUtil.ParseAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ValidRoot : IBinaryConvertible {
          [Ignore]
          [ProvideToContext]
          public string Config => "ok";

          public Mid Middle { get; } = new();
        }

        [BinarySchema]
        [BasePositionScope]
        public sealed partial class Mid : IBinaryConvertible {
          public Consumer Leaf { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Consumer : IBinaryConvertible {
          [InjectFromContext]
          public string Config { get; set; } = "";
        }
        """);
    foreach (var c in validAcrossPositionScope) {
      Assert.IsEmpty(c.Diagnostics);
    }

    // Member [ProvideToContext] declared AFTER Consumer fails graph validation.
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
          [ProvideToContext]
          public string Config => "too_late";
        }

        [BinarySchema]
        public sealed partial class Consumer : IBinaryConvertible {
          [InjectFromContext]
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
        [ProvideToContext]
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
        [ProvideToContext(typeof(IDisposable))]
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
          [ProvideToContext]
          [WDeferTo("Data")]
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
        [ProvideToContext]
        public sealed partial class Holder : IBinaryConvertible {
          public BadInject Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class BadInject : IBinaryConvertible {
          [InjectFromContext]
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
          [ProvideToContext]
          public byte Version { get; set; }

          public TreeNode? RootNode { get; set; }
        }

        [BinarySchema]
        public sealed partial class TreeNode : IBinaryConvertible {
          [InjectFromContext]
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
        [ProvideToContext(typeof(IHasVersion))]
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

  [Test]
  public void TestKeyedProvideAndInjectValidationAndIsolation() {
    var mismatched = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum CtxKey { Primary, Secondary }

        [BinarySchema]
        [ProvideToContext("Alpha")]
        public sealed partial class Root : IBinaryConvertible {
          public Child Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Child : IBinaryConvertible {
          [InjectFromContext]
          public Root Unkeyed { get; set; } = null!;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        mismatched[0].Diagnostics,
        ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor);

    var enumTypeMismatch = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum EnumOne { Slot = 1 }
        public enum EnumTwo { Slot = 1 }

        [BinarySchema]
        [ProvideToContext(EnumOne.Slot)]
        public sealed partial class Root : IBinaryConvertible {
          public Child Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Child : IBinaryConvertible {
          [InjectFromContext(EnumTwo.Slot)]
          public Root WrongEnum { get; set; } = null!;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        enumTypeMismatch[0].Diagnostics,
        ProvideValidator.MISSING_PROVIDE_RULE.DiagnosticDescriptor);

    var invalidAndDuplicateKeys = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ProvideToContext("   ")]
        [ProvideToContext("Ok", Key = "Other")]
        [ProvideToContext(Key = typeof(int))]
        public sealed partial class BadProvider : IBinaryConvertible {
          public BadConsumer Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class BadConsumer : IBinaryConvertible {
          [InjectFromContext("")]
          public BadProvider? EmptyKey { get; set; }

          [InjectFromContext("A", Key = "B")]
          public BadProvider? DupKey { get; set; }

          [InjectFromContext(123)]
          public BadProvider? IntKey { get; set; }

          [InjectFromContext(Key = typeof(int))]
          public BadProvider? TypeKey { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        invalidAndDuplicateKeys[0].Diagnostics,
        ProvideValidator.PROVIDE_INVALID_KEY_RULE.DiagnosticDescriptor,
        ProvideValidator.PROVIDE_DUPLICATE_KEY_RULE.DiagnosticDescriptor,
        ProvideValidator.PROVIDE_INVALID_KEY_RULE.DiagnosticDescriptor);
    BinarySchemaTestUtil.AssertDiagnostics(
        invalidAndDuplicateKeys[1].Diagnostics,
        InjectValidator.INJECT_INVALID_KEY_RULE.DiagnosticDescriptor,
        InjectValidator.INJECT_DUPLICATE_KEY_RULE.DiagnosticDescriptor,
        InjectValidator.INJECT_INVALID_KEY_RULE.DiagnosticDescriptor,
        InjectValidator.INJECT_INVALID_KEY_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestIgnoreWithProvideOnReadNewProducesDiagnostic() {
    var parsed = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class Helper { }

        [BinarySchema]
        public sealed partial record ReadNewWithIgnoredProvide(byte Value) : IBinaryDeserializable {
          [Ignore]
          [ProvideToContext]
          public Helper IgnoredHelper { get; } = new();
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed[0].Diagnostics,
        ProvideValidator.PROVIDE_CANNOT_BE_ON_SKIPPED_MEMBER_IN_READ_NEW_RULE.DiagnosticDescriptor);

    var validMutableIgnoredProvide = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public sealed class Helper { }

        [BinarySchema]
        public sealed partial class MutableWithIgnoredProvide : IBinaryDeserializable {
          [Ignore]
          [ProvideToContext]
          public Helper IgnoredHelper { get; } = new();

          public HelperConsumer Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class HelperConsumer : IBinaryDeserializable {
          [InjectFromContext]
          public Helper Helper { get; set; } = null!;
        }
        """);
    foreach (var c in validMutableIgnoredProvide) {
      Assert.IsEmpty(c.Diagnostics);
    }
  }
}

