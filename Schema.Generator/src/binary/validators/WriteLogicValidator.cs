using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class WriteLogicValidator : IMethodMemberValidator {
  public static readonly Rule
      WRITE_LOGIC_MUST_BE_USED_ON_A_METHOD_WITH_CORRECT_ARG
          = new(
              $"{nameof(WriteLogicAttribute)} must be used on a method with a single {nameof(IBinaryWriter)} parameter",
              $"Member '{{0}}' must be a method with just a single {nameof(IBinaryWriter)} parameter.");

  public void Validate(IBetterSymbol memberSymbol,
                       ISchemaMethodMember methodMember) {
    var methodSymbol = memberSymbol.Symbol as IMethodSymbol;
    var isMethod = methodSymbol != null;
    var hasCorrectParameters
        = methodSymbol is { Parameters.Length: 1 } &&
          methodSymbol.Parameters[0]
                      .Type.IsType<IBinaryWriter>();

    if (!(isMethod && hasCorrectParameters) &&
        memberSymbol.HasAttribute<WriteLogicAttribute>()) {
      memberSymbol.Report(
          WRITE_LOGIC_MUST_BE_USED_ON_A_METHOD_WITH_CORRECT_ARG);
    }
  }
}

