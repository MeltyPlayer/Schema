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

  public static readonly Rule INVALID_DYNAMIC_WIDTH_MEMBER_RULE
      = new(
          $"Invalid runtime width member for {nameof(IntegerFormatAttribute)}",
          $"Member '{{0}}' specifies a width member on {nameof(IntegerFormatAttribute)} that was not found, appears later, or does not have type {nameof(IntegerType)}.");

  public static readonly Rule DYNAMIC_WIDTH_CANNOT_USE_FIXUP_RULE
      = new(
          "Runtime width [IntegerFormat] cannot combine with fixup attributes",
          "Member '{0}' cannot combine runtime-width [IntegerFormat] with [WPointerTo*] or [WSizeOf*].");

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
    var hasDynamicWidth = intFormatAttr?.WidthMemberName != null;
    if (intFormatAttr is { IntegerType: IntegerType.Undefined } &&
        !hasTypeSyntaxIntFormat &&
        !hasDynamicWidth) {
      memberSymbol.Report(INVALID_INTEGER_FORMAT_RULE);
    }

    var unwrappedMemberType = valueMember.MemberType;
    while (unwrappedMemberType is ISequenceMemberType seqMember) {
      unwrappedMemberType = seqMember.ElementType;
    }

    var intMemberType = unwrappedMemberType as IIntegerMemberType;
    if (intMemberType is { HasInvalidDynamicFormatWidth: true }) {
      memberSymbol.Report(INVALID_DYNAMIC_WIDTH_MEMBER_RULE);
    }
    if (intMemberType is { DynamicFormatWidthChain: not null } &&
        (intMemberType.PointerToAttribute != null ||
         intMemberType.AccessChainToSizeOf != null ||
         intMemberType.SizeOfStream ||
         intMemberType.SizeOfBasePositionScope)) {
      memberSymbol.Report(DYNAMIC_WIDTH_CANNOT_USE_FIXUP_RULE);
    }

    var unwrappedTypeInfo = typeInfo;
    while (unwrappedTypeInfo is ISequenceTypeInfo seqTypeInfo) {
      unwrappedTypeInfo = seqTypeInfo.ElementTypeInfo;
    }

    var isBoolOrBoolSequence = unwrappedTypeInfo?.Kind == SchemaTypeKind.BOOL;
    if (isBoolOrBoolSequence &&
        valueMember.MemberType is not IConverterMemberType &&
        intFormatAttr is not { IntegerType: not IntegerType.Undefined } &&
        !hasTypeSyntaxIntFormat &&
        !hasDynamicWidth) {
      memberSymbol.Report(BOOLEAN_NEEDS_INTEGER_FORMAT_RULE);
    }
  }
}