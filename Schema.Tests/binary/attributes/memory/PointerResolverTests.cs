using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class PointerResolverTests {
  [Test]
  public void TestRAtPointerWithResolverCodegen() {
    BinarySchemaTestUtil.AssertReaderGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryDeserializable {
          [Ignore]
          private ISchemaPointerResolver<uint> resolver_ = null!;

          public uint Ptr { get; set; }

          [RAtPointerOrNull(nameof(Ptr), 0, Resolver = nameof(resolver_), AddressMask = 0x00FFFFFF, PointerOrigin = 0x100)]
          public Item? Target { get; set; }
        }

        [BinarySchema]
        public partial class Item : IBinaryConvertible {
          public uint X { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Ptr (4 B, U32)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Target: @Ptr (4 B, Item)<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Ptr = br.ReadUInt32();
            if (this.Ptr != 0) {
              var _outerBr = br;
              var _resolved = this.resolver_.TryOpenReaderAt(unchecked((uint) (((long) ((unchecked((ulong) (this.Ptr)) & 0xFFFFFFUL)) - (256L)))), out var _resolvedBr);
              if (_resolved && _resolvedBr != null) {
                try {
                  br = _resolvedBr;
                  this.Target = br.ReadNew<Item>();
                }
                finally {
                  br = _outerBr;
                  (_resolvedBr as IDisposable)?.Dispose();
                }
              }
              else {
                (_resolvedBr as IDisposable)?.Dispose();
                this.Target = null;
              }
            }
            else {
              this.Target = null;
            }
          }
        }

        """);
  }

  [Test]
  public void TestResolverIncompatibleWithBaseModes() {
    var baseDiags = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryDeserializable {
          [Ignore]
          public ISchemaPointerResolver<uint> Resolver { get; set; } = null!;

          public uint BasePos { get; set; }
          public uint Ptr { get; set; }

          [RAtPointer(nameof(Ptr), Base = nameof(BasePos), Resolver = nameof(Resolver))]
          public int Value { get; set; }
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        baseDiags,
        PointerBaseAndSharedValidator.CANNOT_COMBINE_POINTER_BASE_MODES_RULE
                                     .DiagnosticDescriptor);

    var ptrsDiags = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryDeserializable {
          [Ignore]
          public ISchemaPointerResolver<uint> Resolver { get; set; } = null!;

          [RPointersToElements(typeof(uint), SelfRelative = true, Resolver = nameof(Resolver))]
          [ElementCount(2)]
          public int[] Values { get; set; } = [];
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        ptrsDiags,
        PointerBaseAndSharedValidator.CANNOT_COMBINE_POINTER_BASE_MODES_RULE
                                     .DiagnosticDescriptor);
  }

  [Test]
  public void TestResolverMustImplementInterface() {
    var diags = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryDeserializable {
          [Ignore]
          public string NotAResolver { get; set; } = "";

          public uint Ptr { get; set; }

          [RAtPointer(nameof(Ptr), Resolver = nameof(NotAResolver))]
          public int Value { get; set; }
        }
        """).Diagnostics;
    BinarySchemaTestUtil.AssertDiagnostics(
        diags,
        PointerBaseAndSharedValidator
            .POINTER_RESOLVER_MUST_IMPLEMENT_INTERFACE_RULE
            .DiagnosticDescriptor);
  }
}

