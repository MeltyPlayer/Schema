using schema.binary.steps;


namespace schema.binary.steps;

public sealed record FixedExpectationBinaryStep
    : IBinaryStep {
  public required FixedExpectationModel Expectation { get; init; }
}

