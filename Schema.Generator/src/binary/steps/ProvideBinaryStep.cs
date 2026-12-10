using schema.binary;
using schema.util.generators;

namespace schema.binary.steps;

public sealed record ProvideBinaryStep : IBinaryStep {
  public required string MemberName { get; init; }
  public required EquatableArray<ProvideModel> Provides { get; init; }
  public required bool RequiresNullCheck { get; init; }
}
