using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class ExtensionFeatureValidators : IValueMemberValidator {
  public static readonly Rule TRANSFORM_INVALID_TYPE_RULE
      = new(
          $"Invalid {nameof(StreamTransformAttribute)} type",
          $"\"{{0}}\" specifies a {nameof(StreamTransformAttribute)} type that is not an instantiable {nameof(IStreamTransform)} implementation.");

  public static readonly Rule TRANSFORM_SELECTOR_INVALID_RULE
      = new(
          $"Invalid {nameof(SelectStreamTransformAttribute)} method",
          $"\"{{0}}\" specifies a {nameof(SelectStreamTransformAttribute)} method that was not found, has parameters, or does not return {nameof(IStreamTransform)}?.");

  public static readonly Rule CANNOT_COMBINE_STREAM_TRANSFORM_AND_SELECT_RULE
      = new(
          $"Cannot combine [{nameof(StreamTransformAttribute)}] and [{nameof(SelectStreamTransformAttribute)}]",
          $"\"{{0}}\" cannot combine [{nameof(StreamTransformAttribute)}] and [{nameof(SelectStreamTransformAttribute)}] on the same target.");

  public static readonly Rule AMBIGUOUS_DI_CONSTRUCTOR_RULE
      = new(
          $"Multiple constructors declare [{nameof(InjectFromContextAttribute)}] parameters",
          $"\"{{0}}\" declares multiple constructors with [{nameof(InjectFromContextAttribute)}] parameters; at most one DI constructor is allowed.");

  public static readonly Rule DI_CONSTRUCTOR_UNANNOTATED_PARAMS_RULE
      = new(
          $"DI constructor must annotate all parameters with [{nameof(InjectFromContextAttribute)}]",
          $"\"{{0}}\" references a type whose DI constructor mixes [{nameof(InjectFromContextAttribute)}] and unannotated parameters.");

  public static readonly Rule CHILD_DI_CTOR_REQUIRES_SETTABLE_MEMBER_RULE
      = new(
          "Read-only property cannot hold child requiring DI constructor",
          "Member '{0}' is read-only, so parent cannot construct its DI-constructor child type without a setter or ReadNew constructor.");

  public static readonly Rule BINARY_CONVERTER_INVALID_TYPE_RULE
      = new(
          $"Invalid {nameof(BinaryConverterAttribute)} type",
          $"Member '{{0}}' specifies a {nameof(BinaryConverterAttribute)} type that is not an instantiable IBinaryConverter<T> matching the member type.");

  public static readonly Rule WCHECKSUM_INVALID_METHOD_RULE
      = new(
          $"Invalid {nameof(WChecksumAttribute)} compute method",
          $"Member '{{0}}' specifies a compute method on {nameof(WChecksumAttribute)} that was not found or does not return an integer given ReadOnlySpan<byte>.");

  public static readonly Rule WCHECKSUM_INVALID_TARGET_RULE
      = new(
          $"Invalid {nameof(WChecksumAttribute)} target member",
          $"Member '{{0}}' specifies a start or end member on {nameof(WChecksumAttribute)} that could not be resolved.");

  public static readonly Rule VALIDATE_RANGE_INVALID_RULE
      = new(
          $"Invalid {nameof(ValidateRangeAttribute)} bounds",
          $"Member '{{0}}' has {nameof(ValidateRangeAttribute)} on an unsupported member type or with incompatible/inverted min/max bounds.");

  public static readonly Rule ASSERT_INVALID_METHOD_RULE
      = new(
          $"Invalid {nameof(AssertAttribute)} predicate method",
          $"\"{{0}}\" specifies an {nameof(AssertAttribute)} method that was not found or does not return bool.");

  public static readonly Rule READ_NEW_MISSING_CONSTRUCTOR_RULE
      = new(
          "Immutable type has no matching deserialization constructor",
          "Type '{0}' requires constructor-based ReadNew generation, but has no parameterless constructor and no constructor whose parameters match its serialized members.");

  public static readonly Rule READ_NEW_CANNOT_SELF_PROVIDE_RULE
      = new(
          "Immutable type cannot use container [ProvideToContext]",
          "Type '{0}' uses ReadNew constructor/init deserialization and cannot use [ProvideToContext] on the container itself; place [ProvideToContext] on specific members instead.");

  public static readonly Rule READ_NEW_CANNOT_ASSIGN_CHILD_PARENT_RULE
      = new(
          "Immutable type cannot assign IChildOf<Self>.Parent",
          "Type '{0}' uses ReadNew constructor/init deserialization and cannot contain IChildOf<Parent> members because the parent instance is not constructed until after fields are read.");

  public static readonly Rule READ_NEW_REQUIRES_STATIC_METHOD_RULE
      = new(
          "Member predicates on immutable types must be static",
          "Type '{0}' uses ReadNew constructor/init deserialization, so member [Assert] and [UntilPredicate] methods must be static.");

  public static readonly Rule READ_NEW_CANNOT_RUN_INSTANCE_RLOGIC_RULE
      = new(
          "Immutable types do not support instance [RLogic]",
          "Type '{0}' uses ReadNew constructor/init deserialization and cannot use instance [RLogic] methods.");

  public static readonly Rule READ_NEW_READONLY_FIXED_ARRAY_RULE
      = new(
          "Immutable types do not support getter-only fixed arrays without a length attribute",
          "Type '{0}' uses ReadNew constructor/init deserialization and cannot deserialize a getter-only fixed-size array/Memory property whose length comes only from its instance initializer.");

  public static void ValidateContainer(
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      TransformModel? transform,
      EquatableArray<AssertMethodModel> assertMethods,
      ReadNewModel? readNewModel = null,
      DiConstructorModel? containerDiCtor = null) {
    ReportTransformDiagnostics_(containerSymbol, transform);
    if (containerDiCtor != null) {
      if (containerDiCtor.Error == DiConstructorError.AMBIGUOUS_DI_CONSTRUCTORS) {
        containerSymbol.Report(AMBIGUOUS_DI_CONSTRUCTOR_RULE);
      } else {
        ReportDiParamDiagnostics_(containerSymbol, containerDiCtor);
      }
    }

    foreach (var assertModel in assertMethods) {
      if (!assertModel.IsValid) {
        containerSymbol.Report(ASSERT_INVALID_METHOD_RULE);
        break;
      }
    }

    if (readNewModel != null) {
      if (readNewModel.HasMissingConstructor) {
        containerSymbol.Report(READ_NEW_MISSING_CONSTRUCTOR_RULE);
      }
      if (readNewModel.HasSelfProvideError) {
        containerSymbol.Report(READ_NEW_CANNOT_SELF_PROVIDE_RULE);
      }
      if (readNewModel.HasChildParentCycleError) {
        containerSymbol.Report(READ_NEW_CANNOT_ASSIGN_CHILD_PARENT_RULE);
      }
      if (readNewModel.HasNonStaticMethodError) {
        containerSymbol.Report(READ_NEW_REQUIRES_STATIC_METHOD_RULE);
      }
      if (readNewModel.HasReadLogicError) {
        containerSymbol.Report(READ_NEW_CANNOT_RUN_INSTANCE_RLOGIC_RULE);
      }
      if (readNewModel.HasReadOnlyFixedArrayError) {
        containerSymbol.Report(READ_NEW_READONLY_FIXED_ARRAY_RULE);
      }
      foreach (var p in readNewModel.ConstructorParams) {
        if (p.DiParam is { } diParam) {
          ReportSingleDiParamDiagnostic_(containerSymbol, diParam);
        }
      }
    }
  }

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? memberTypeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    ReportTransformDiagnostics_(memberSymbol, valueMember.Transform);

    if (valueMember.MemberType is IConverterMemberType convMember &&
        !convMember.IsConverterValid) {
      ReportHelperDiOrInvalidDiagnostics_(
          memberSymbol,
          convMember.DiConstructor,
          BINARY_CONVERTER_INVALID_TYPE_RULE);
    }

    var unwrappedContainer = valueMember.MemberType switch {
        IContainerMemberType cm => cm,
        ISequenceMemberType { ElementType: IContainerMemberType elemCm } => elemCm,
        IGenericMemberType { ConstraintType: IContainerMemberType gCm } => gCm,
        _ => null,
    };
    if (valueMember is {
            IsChunkMember: false,
            MemberType: IContainerMemberType {
                IsReadOnly: true,
                IsStruct: false,
                HasAccessibleParameterlessCtor: false,
                DiConstructor: { HasDiConstructor: true },
            }
        }) {
      var ownerType = memberSymbol.GetContainingType()?.TypedSymbol;
      if (ownerType != null &&
          !ReadNewParser.AnalyzePreMemberParse(ownerType).UsesReadNewConstruction) {
        memberSymbol.Report(CHILD_DI_CTOR_REQUIRES_SETTABLE_MEMBER_RULE);
      }
    }

    if (unwrappedContainer?.DiConstructor is { Error: DiConstructorError.AMBIGUOUS_DI_CONSTRUCTORS }) {
      memberSymbol.Report(AMBIGUOUS_DI_CONSTRUCTOR_RULE);
    }

    if (valueMember.MemberType is IIntegerMemberType { Checksum: { } checksum }) {
      if (checksum.HasInvalidCompute) {
        memberSymbol.Report(WCHECKSUM_INVALID_METHOD_RULE);
      }
      if (checksum.HasInvalidTarget) {
        memberSymbol.Report(WCHECKSUM_INVALID_TARGET_RULE);
      }
    }

    if (valueMember.ValidateRange is { IsValid: false }) {
      memberSymbol.Report(VALIDATE_RANGE_INVALID_RULE);
    }

    foreach (var assertModel in valueMember.AssertMethods) {
      if (!assertModel.IsValid) {
        memberSymbol.Report(ASSERT_INVALID_METHOD_RULE);
        break;
      }
    }
  }

  private static void ReportTransformDiagnostics_(
      IBetterSymbol targetSymbol,
      TransformModel? transform) {
    if (transform == null || transform.IsValid) {
      return;
    }

    if (transform.HasConflictingAttributes) {
      targetSymbol.Report(CANNOT_COMBINE_STREAM_TRANSFORM_AND_SELECT_RULE);
      return;
    }

    if (transform.Kind == TransformKind.SELECTOR_METHOD) {
      if (transform.SelectorRequiresStaticInReadNew) {
        targetSymbol.Report(READ_NEW_REQUIRES_STATIC_METHOD_RULE);
      } else {
        targetSymbol.Report(TRANSFORM_SELECTOR_INVALID_RULE);
      }
      return;
    }

    ReportHelperDiOrInvalidDiagnostics_(
        targetSymbol,
        transform.DiConstructor,
        TRANSFORM_INVALID_TYPE_RULE);
  }

  private static void ReportHelperDiOrInvalidDiagnostics_(
      IBetterSymbol targetSymbol,
      DiConstructorModel? diCtor,
      Rule fallbackInvalidTypeRule) {
    if (diCtor == null || diCtor.Error == DiConstructorError.NO_VALID_CONSTRUCTOR) {
      targetSymbol.Report(fallbackInvalidTypeRule);
      return;
    }

    if (diCtor.Error == DiConstructorError.AMBIGUOUS_DI_CONSTRUCTORS) {
      targetSymbol.Report(AMBIGUOUS_DI_CONSTRUCTOR_RULE);
      return;
    }

    if (diCtor.Error == DiConstructorError.UNANNOTATED_PARAMS_IN_DI_CONSTRUCTOR) {
      targetSymbol.Report(DI_CONSTRUCTOR_UNANNOTATED_PARAMS_RULE);
      return;
    }

    if (!diCtor.IsAccessible) {
      targetSymbol.Report(fallbackInvalidTypeRule);
      return;
    }

    ReportDiParamDiagnostics_(targetSymbol, diCtor);
  }

  private static void ReportDiParamDiagnostics_(
      IBetterSymbol targetSymbol,
      DiConstructorModel diCtor) {
    foreach (var p in diCtor.Params) {
      ReportSingleDiParamDiagnostic_(targetSymbol, p);
    }
  }

  private static void ReportSingleDiParamDiagnostic_(
      IBetterSymbol targetSymbol,
      DiConstructorParamModel p) {
    if (p.HasDuplicateKey) {
      targetSymbol.Report(InjectValidator.INJECT_DUPLICATE_KEY_RULE);
    } else if (p.HasInvalidKey) {
      targetSymbol.Report(InjectValidator.INJECT_INVALID_KEY_RULE);
    }
    if (p.TargetsMarkerType) {
      targetSymbol.ReportDiagnosticModel(
          schema.util.diagnostics.DiagnosticModel.Create(
              InjectValidator.INJECT_CANNOT_TARGET_MARKER_TYPE_RULE.DiagnosticDescriptor,
              targetSymbol.Symbol.Locations.FirstOrDefault(),
              p.ParameterName,
              p.RawTypeDisplayName));
    }
  }
}
