using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public interface IValidator;

public interface IContainerValidator : IValidator {
  void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol);
}

public interface IMethodMemberValidator : IValidator {
  void Validate(IBetterSymbol memberSymbol, ISchemaMethodMember methodMember);
}

public interface IValueMemberValidator : IValidator {
  void Validate(IBetterSymbol memberSymbol,
                ITypeInfo? memberTypeInfo,
                ISchemaValueMember valueMember,
                BoundMemberAttributes boundAttributes);
}