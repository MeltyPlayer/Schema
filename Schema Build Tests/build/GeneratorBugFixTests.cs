using System.IO;
using System.Threading;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.autoInterface;
using schema.binary;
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
}

