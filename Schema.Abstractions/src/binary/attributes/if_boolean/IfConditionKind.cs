namespace schema.binary.attributes;

/// <summary>
///   Specifies the kind of condition evaluated to decide whether a nullable member is read.
/// </summary>
public enum IfConditionKind {
  BooleanTrue,
  BooleanFalse,
  FlagSet,
  FlagNotSet,
  Compare,
  RemainingBytesAtLeast,
}

