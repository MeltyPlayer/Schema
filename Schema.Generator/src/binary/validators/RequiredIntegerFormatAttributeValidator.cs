using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class RequiredIntegerFormatAttributeValidator
    : IValueMemberValidator {
  public static readonly Rule BOOLEAN_NEEDS_INTEGER_FORMAT_RULE
      = new(
          $"Boolean needs {nameof(IntegerFormatAttribute)}",
          $"Boolean member '{{0}}' needs a valid {nameof(IntegerFormatAttribute)}.");

  public static readonly Rule INVALID_INTEGER_FORMAT_RULE
      = new(
          $"Invalid {nameof(IntegerFormatAttribute)}",
          $"Member '{{0}}' specifies IntegerType.Undefined in {nameof(IntegerFormatAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var intFormatAttr = memberSymbol.GetAttribute<IntegerFormatAttribute>();
    var hasTypeSyntaxIntFormat =
        memberSymbol.Symbol
                    .GetAttributeData<IntegerFormatAttribute>()
                    .Any(a => WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
                             a,
                             out _));
    if (intFormatAttr is { IntegerType: IntegerType.Undefined } &&
        !hasTypeSyntaxIntFormat) {
      memberSymbol.Report(INVALID_INTEGER_FORMAT_RULE);
    }

    var isBoolOrBoolSequence =
        typeInfo?.Kind == SchemaTypeKind.BOOL ||
        typeInfo is ISequenceTypeInfo {
            ElementTypeInfo.Kind: SchemaTypeKind.BOOL
        };
    if (isBoolOrBoolSequence &&
        intFormatAttr is not { IntegerType: not IntegerType.Undefined } &&
        !hasTypeSyntaxIntFormat) {
      memberSymbol.Report(BOOLEAN_NEEDS_INTEGER_FORMAT_RULE);
    }
  }
}