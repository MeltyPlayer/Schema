using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class KnownStructCannotBeReadOnlyValidator
    : IValueMemberValidator {
  public static readonly Rule READ_ONLY_KNOWN_STRUCT_NOT_SUPPORTED_RULE
      = new(
          "Read-only known struct member not supported",
          "Read-only known struct member '{0}' is not supported when reading.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var memberType = valueMember.MemberType;
    if (memberType is IGenericMemberType genericMemberType) {
      memberType = genericMemberType.ConstraintType;
    }

    if (!valueMember.IsChunkMember &&
        memberType is IKnownStructMemberType { IsReadOnly: true } &&
        (memberSymbol.GetContainingType()
                     ?.TypedSymbol.IsBinaryDeserializable() ??
         true)) {
      memberSymbol.Report(READ_ONLY_KNOWN_STRUCT_NOT_SUPPORTED_RULE);
    }
  }
}

