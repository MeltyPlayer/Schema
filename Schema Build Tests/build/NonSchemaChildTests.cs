using NUnit.Framework;

using schema.binary;


namespace build;

internal partial class NonSchemaChildTests {
  public class HandWrittenInner : IBinaryConvertible {
    private int unusedPrivate_;

    public void Read(IBinaryReader br) {
      this.unusedPrivate_ = br.ReadByte();
    }

    public void Write(IBinaryWriter bw) {
      bw.WriteByte((byte) this.unusedPrivate_);
    }
  }

  [BinarySchema]
  public partial class NonSchemaChildWrapper : IBinaryConvertible {
    public HandWrittenInner Inner { get; } = new();
  }

  [Test]
  public void TestNonBinarySchemaChildDoesNotGenerateSchemaSize() {
    Assert.IsNull(typeof(NonSchemaChildWrapper).GetField("SCHEMA_SIZE"));
  }
}

