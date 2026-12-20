using schema.binary.attributes;

namespace schema.binary.types;

[BinarySchema]
[TrackMemberScopes]
public partial class ExternalPayloadContainer : IBinaryConvertible {
  public ushort Header { get; set; }

  [ElementCount(IntegerType.Byte)]
  public byte[] Payload { get; set; } = [];

  public uint Footer { get; set; }
}

[BinarySchema]
[TrackMemberScopes]
public partial class ExternalParentContainer : IBinaryConvertible {
  public uint BaseMarker { get; set; }

  [ElementCount(IntegerType.Byte)]
  public byte[] SharedData { get; set; } = [];
}

