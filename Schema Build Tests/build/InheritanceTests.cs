using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class InheritanceTests {
  public class BaseContainer {
    public virtual byte Header { get; protected set; }
    public byte BaseCount { get; } = 3;
  }

  [BinarySchema]
  public partial class DerivedContainer : BaseContainer, IBinaryConvertible {
    public override byte Header { get; protected set; }

    [RSequenceLengthSource(nameof(BaseCount))]
    public byte[] Values { get; set; }
  }

  [Test]
  public async Task TestDerivedOverriddenAndInheritedMembersRoundTrip() {
    var obj = new DerivedContainer {
        Values = [10, 20, 30],
    };
    typeof(BaseContainer).GetProperty(nameof(BaseContainer.Header))!
                         .SetValue(obj, (byte) 7);

    var bw = new SchemaBinaryWriter();
    obj.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 7, 3, 10, 20, 30 }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<DerivedContainer>();
    Assert.AreEqual(7, read.Header);
    Assert.AreEqual(3, read.BaseCount);
    CollectionAssert.AreEqual(new byte[] { 10, 20, 30 }, read.Values);
  }
}

