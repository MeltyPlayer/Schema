using schema.binary.attributes;

namespace schema.binary;

public partial class StringEncodingTests {
  [BinarySchema]
  public partial class Wrapper {
    [StringLength(10)]
    [StringEncoding(StringEncodingType.ShiftJis)]
    public string Field { get; set; }
  }
}