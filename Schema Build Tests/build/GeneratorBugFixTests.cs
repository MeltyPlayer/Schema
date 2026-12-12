using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.autoInterface;
using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class GeneratorBugFixTests {
  public enum SignedKind {
    MINUS_ONE = -1,
    ZERO = 0,
  }

  [GenerateInterface]
  public partial class InitAndDefaultsTarget {
    public uint Id { get; init; }
    public string ReadWrite { get; set; } = "";

    public string Format(
        char quote = '\'',
        string escaped = "a\"b\\c\nd",
        float ratio = 1.5f,
        decimal price = 1.25m,
        SignedKind kind = SignedKind.MINUS_ONE,
        CancellationToken ct = default)
      => $"{quote}:{escaped}:{ratio}:{price}:{kind}:{ct.CanBeCanceled}";
  }

  public partial class Outer<T> {
    [BinarySchema]
    public partial class Inner : IBinaryConvertible {
      public byte @object { get; set; }
    }
  }

  public partial class Outer<T1, T2> {
    [BinarySchema]
    public partial class Inner : IBinaryConvertible {
      public ushort @event { get; set; }
    }
  }

  [BinarySchema]
  protected internal partial class ProtectedInternalSchema : IBinaryConvertible {
    public byte Tag { get; set; }
  }

  [BinarySchema]
  private protected partial class PrivateProtectedSchema : IBinaryConvertible {
    public ushort Kind { get; set; }
  }

  [Test]
  public void TestAutoInterfaceInitAndDefaultsCompileAndExecute() {
    IInitAndDefaultsTarget target = new InitAndDefaultsTarget {
        Id = 42,
        ReadWrite = "ok",
    };
    Assert.AreEqual(42u, target.Id);
    Assert.AreEqual("ok", target.ReadWrite);
    Assert.IsNotEmpty(target.Format());
  }

  [Test]
  public async Task TestNestedGenericAndAccessibilitySchemasRoundTrip() {
    var inner1 = new Outer<int>.Inner { @object = 0xAB };
    var bw1 = new SchemaBinaryWriter();
    inner1.Write(bw1);
    using var br1 = new SchemaBinaryReader(
        new MemoryStream(await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw1)));
    Assert.AreEqual(0xAB, br1.ReadNew<Outer<int>.Inner>().@object);

    var inner2 = new Outer<int, string>.Inner { @event = 0x1234 };
    var bw2 = new SchemaBinaryWriter();
    inner2.Write(bw2);
    using var br2 = new SchemaBinaryReader(
        new MemoryStream(await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw2)));
    Assert.AreEqual(0x1234, br2.ReadNew<Outer<int, string>.Inner>().@event);

    var protectedInternal = new ProtectedInternalSchema { Tag = 0x7E };
    var bw3 = new SchemaBinaryWriter();
    protectedInternal.Write(bw3);
    using var br3 = new SchemaBinaryReader(
        new MemoryStream(await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw3)));
    Assert.AreEqual(0x7E, br3.ReadNew<ProtectedInternalSchema>().Tag);

    var privateProtected = new PrivateProtectedSchema { Kind = 0x9F01 };
    var bw4 = new SchemaBinaryWriter();
    privateProtected.Write(bw4);
    using var br4 = new SchemaBinaryReader(
        new MemoryStream(await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw4)));
    Assert.AreEqual(0x9F01, br4.ReadNew<PrivateProtectedSchema>().Kind);
  }

  [BinarySchema]
  public partial class NestedGenericHost : IBinaryConvertible {
    public Outer<int>.Inner Item { get; set; } = new();
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("data")]
  public partial class Uint64AndKeywordContainer : IBinaryConvertible {
    [WElementCountOf(nameof(@object))]
    [IntegerFormat(SchemaIntegerType.UInt24)]
    public int @new { get; private set; }

    [RElementCount(nameof(@new))]
    [PointersToElements(SchemaIntegerType.UInt64)]
    [WDeferWithin("data")]
    public List<string> @object { get; set; } = [];

    [WCharCountOf(nameof(NullableText))]
    [IntegerFormat(SchemaIntegerType.UInt24)]
    private int nullableLen_;

    [RCharCount(nameof(nullableLen_))]
    public string? NullableText { get; set; }

    [WPointerToOrNull(nameof(UlongTarget), -1)]
    public uint NegativeUIntPtr { get; private set; }

    [RAtPointerOrNull(nameof(NegativeUIntPtr), -1)]
    [WDeferWithin("data")]
    public uint? UlongTarget { get; set; }

    [WSizeOfMember(nameof(UlongScoped))]
    public ulong SizeU64 { get; private set; }

    [RScopedSize(nameof(SizeU64))]
    public Outer<byte>.Inner UlongScoped { get; } = new();
  }

  public interface IExplicitSample {
    int ExplicitProp { get; }
  }

  public class BaseWithHiddenAndPrivateMembers : IExplicitSample {
    private int hiddenPrivateField_ = 99;
    public byte Shadowed { get; set; } = 1;
    public event Action? IgnoredEvent;
    int IExplicitSample.ExplicitProp => this.hiddenPrivateField_;
    public int UsePrivate() => this.hiddenPrivateField_;
  }

  [BinarySchema]
  public partial class DerivedFilteringContainer
      : BaseWithHiddenAndPrivateMembers, IBinaryConvertible {
    public new byte Shadowed { get; set; } = 2;
  }

  [Test]
  public async Task TestNestedGenericMemberAndKeywordAndInheritanceFixes() {
    var host = new NestedGenericHost { Item = new Outer<int>.Inner { @object = 0x55 } };
    await BinarySchemaAssert.WritesAndReadsIdentically(host);

    var u64 = new Uint64AndKeywordContainer {
        @object = ["hello", "world"],
        NullableText = "abc",
        UlongTarget = 777,
    };
    u64.UlongScoped.@object = 0x12;

    var ms = new MemoryStream();
    var bw = new SchemaBinaryWriter();
    u64.Write(bw);
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;
    var parsed = new SchemaBinaryReader(ms).ReadNew<Uint64AndKeywordContainer>();
    CollectionAssert.AreEqual(u64.@object, parsed.@object);
    Assert.AreEqual("abc", parsed.NullableText);
    Assert.AreEqual(777u, parsed.UlongTarget);
    Assert.AreEqual(0x12, parsed.UlongScoped.@object);

    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DerivedFilteringContainer { Shadowed = 9 });
  }

  public interface IUnionPayload : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class UnionWithSharedDefaultHost : IBinaryConvertible {
    public byte Kind { get; private set; }

    [SwitchOn(nameof(Kind))]
    [SwitchCase(1, typeof(KnownPayload))]
    [SwitchCase(2, typeof(FallbackPayload))]
    [SwitchDefault(typeof(FallbackPayload))]
    public IUnionPayload Body { get; set; } = new FallbackPayload();

    [WSizeOfMember(nameof(NullableOptional))]
    public uint NullOptionalSize { get; private set; }

    [If(SchemaIntegerType.Byte)]
    public KnownPayload? NullableOptional { get; set; }

    [Magic("END")]
    [RPosition]
    public long PositionAfterMagic { get; private set; }

    [CharCount(SchemaIntegerType.ULeb128)]
    public string VarLenStr { get; set; } = "ok";
  }

  [BinarySchema]
  public sealed partial class KnownPayload : IUnionPayload {
    public ushort Value { get; set; }
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("q")]
  public sealed partial class FallbackPayload : IUnionPayload {
    [ElementCount(SchemaIntegerType.Byte)]
    [WDeferWithin("q")]
    public byte[] Extra { get; set; } = [];
  }

  [BinarySchema]
  public readonly partial struct ReadonlyStructWithFixedHalfAndReadonlyVecs : IBinaryConvertible {
    public ReadonlyStructWithFixedHalfAndReadonlyVecs() { }

    [FixedPoint(1, 3, 4)]
    public System.Half HalfVal { get; } = (System.Half) 1.5f;

    public readonly System.Numerics.Vector2[] Vectors { get; } = [new(1, 2)];
  }

  [Test]
  public async Task TestSwitchDefaultNullableIfSizeAndFixedHalfRoundTrip() {
    var packet = new UnionWithSharedDefaultHost {
        Body = new FallbackPayload { Extra = [7, 8] },
        NullableOptional = null,
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(packet);
    Assert.AreEqual(0u, packet.NullOptionalSize);

    var ro = new ReadonlyStructWithFixedHalfAndReadonlyVecs();
    await BinarySchemaAssert.WritesAndReadsIdentically(ro);
  }
}

