using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.autoInterface;
using schema.binary;
using schema.binary.testing;


namespace other.ns {
  [AttributeUsage(AttributeTargets.Class)]
  internal sealed class BinarySchemaAttribute : Attribute;

  [BinarySchema]
  internal class CollidingNonSchemaClass {
    public int Value { get; set; }
  }
}

namespace build {
  internal partial class AttributeResolutionTests {
    [schema.binary.BinarySchema]
    public partial class QualifiedSchemaClass : IBinaryConvertible {
      public ushort Value { get; set; }
    }

    [BinarySchema]
    [GenerateInterface]
    public partial class MultiPartSchema : IBinaryConvertible {
      public byte First { get; set; }
    }

    public partial class MultiPartSchema {
      public ushort Second { get; set; }
    }

    [Test]
    public async Task TestQualifiedAttributeRoundTrip() {
      var obj = new QualifiedSchemaClass { Value = 0x1234 };
      var bw = new SchemaBinaryWriter();
      obj.Write(bw);
      var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

      using var br = new SchemaBinaryReader(new MemoryStream(bytes));
      var read = br.ReadNew<QualifiedSchemaClass>();
      Assert.AreEqual(0x1234, read.Value);
    }

    [Test]
    public async Task TestMultiPartialDeclarationsRoundTrip() {
      IMultiPartSchema obj = new MultiPartSchema {
          First = 0x5A,
          Second = 0xBEEF,
      };
      var bw = new SchemaBinaryWriter();
      obj.Write(bw);
      var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
      CollectionAssert.AreEqual(new byte[] { 0x5A, 0xEF, 0xBE }, bytes);

      using var br = new SchemaBinaryReader(new MemoryStream(bytes));
      var read = br.ReadNew<MultiPartSchema>();
      Assert.AreEqual(0x5A, read.First);
      Assert.AreEqual(0xBEEF, read.Second);
    }

    [Test]
    public void TestUnrelatedBinarySchemaClassIsIgnored() {
      var other = new other.ns.CollidingNonSchemaClass { Value = 42 };
      Assert.AreEqual(42, other.Value);
      Assert.IsNull(
          typeof(other.ns.CollidingNonSchemaClass).GetMethod("Read"));
    }
  }
}

