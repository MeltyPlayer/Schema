namespace schema.binary;

public enum SequenceLengthType {
  Unspecified,
  ImmediateValue,
  OtherMember,
  ConstLength,
  ReadOnly,
  UntilEndOfStream,
  UntilSentinel,
}

