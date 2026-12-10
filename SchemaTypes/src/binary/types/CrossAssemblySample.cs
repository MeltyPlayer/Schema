using schema.binary.attributes;

namespace schema.binary.types;

[BinarySchema]
public partial class ExternalPayloadContainer : IBinaryConvertible {
  public ushort Header { get; set; }

  [SequenceLength(SchemaIntegerType.BYTE)]
  public byte[] Payload { get; set; } = [];

  public uint Footer { get; set; }
}

[BinarySchema]
public partial class ExternalParentContainer : IBinaryConvertible {
  public uint BaseMarker { get; set; }

  [SequenceLength(SchemaIntegerType.BYTE)]
  public byte[] SharedData { get; set; } = [];
}

