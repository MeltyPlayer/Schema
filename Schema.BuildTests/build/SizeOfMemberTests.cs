using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class SizeOfMemberTests {
  [BinarySchema]
  public partial class ParentImpl : IBinaryConvertible {
    public Child Child { get; } = new();

    public int Field { get; set; }
  }

  [BinarySchema]
  public partial class Child : IChildOf<ParentImpl>, IBinaryConvertible {
    public ParentImpl Parent { get; set; }

    [WSizeOfMember(nameof(Parent.Field))]
    private byte fieldSize_;
  }


  [Test]
  public async Task TestSizeOfThroughParent() {
    var parent = new ParentImpl();
    parent.Field = 12;

    var bw = new SchemaBinaryWriter();
    parent.Write(bw);

    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 4, 12, 0, 0, 0 }, bytes);

    using var br = new SchemaBinaryReader(bytes);
    await BinarySchemaAssert.ReadsAndWritesIdentically<ParentImpl>(br);

    br.Position = 0;
    var parsed = br.ReadNew<ParentImpl>();
    Assert.AreEqual(12, parsed.Field);
    Assert.AreSame(parsed, parsed.Child.Parent);
  }
}

