using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class ExtensionFeatureValidators : IValueMemberValidator {
  public static readonly Rule TRANSFORM_INVALID_TYPE_RULE
      = new(
          $"Invalid {nameof(TransformAttribute)} type",
          $"\"{{0}}\" specifies a {nameof(TransformAttribute)} type that is not an instantiable {nameof(IBinaryTransform)} implementation.");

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

  public static readonly Rule BLITTABLE_REQUIRES_UNMANAGED_STRUCT_RULE
      = new(
          $"{nameof(IBinaryBlittable)} requires an unmanaged struct",
          $"Type '{{0}}' implements {nameof(IBinaryBlittable)}, which is only supported on unmanaged structs.");

  public static readonly Rule BLITTABLE_REQUIRES_SEQUENTIAL_PACK1_RULE
      = new(
          $"{nameof(IBinaryBlittable)} requires [StructLayout(LayoutKind.Sequential, Pack = 1)]",
          $"Type '{{0}}' implements {nameof(IBinaryBlittable)} and must be annotated with [StructLayout(LayoutKind.Sequential, Pack = 1)].");

  public static readonly Rule BLITTABLE_UNSUPPORTED_MEMBERS_RULE
      = new(
          $"{nameof(IBinaryBlittable)} type has unsupported members or layout attributes",
          $"Type '{{0}}' implements {nameof(IBinaryBlittable)} but contains padding, alignment, conditional, variable-width, endianness, or non-blittable members.");

  public static void ValidateContainer(
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      TransformModel? transform,
      EquatableArray<AssertMethodModel> assertMethods,
      BlittableErrorFlags blittableErrors) {
    if (transform is { IsValid: false }) {
      containerSymbol.Report(TRANSFORM_INVALID_TYPE_RULE);
    }

    foreach (var assertModel in assertMethods) {
      if (!assertModel.IsValid) {
        containerSymbol.Report(ASSERT_INVALID_METHOD_RULE);
        break;
      }
    }

    if (blittableErrors.HasFlag(BlittableErrorFlags.NOT_UNMANAGED_STRUCT)) {
      containerSymbol.Report(BLITTABLE_REQUIRES_UNMANAGED_STRUCT_RULE);
    }
    if (blittableErrors.HasFlag(BlittableErrorFlags.MISSING_SEQUENTIAL_PACK1_LAYOUT)) {
      containerSymbol.Report(BLITTABLE_REQUIRES_SEQUENTIAL_PACK1_RULE);
    }
    if (blittableErrors.HasFlag(BlittableErrorFlags.HAS_UNSUPPORTED_MEMBERS_OR_MODIFIERS)) {
      containerSymbol.Report(BLITTABLE_UNSUPPORTED_MEMBERS_RULE);
    }
  }

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? memberTypeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    if (valueMember.Transform is { IsValid: false }) {
      memberSymbol.Report(TRANSFORM_INVALID_TYPE_RULE);
    }

    if (valueMember.MemberType is IConverterMemberType { IsConverterValid: false }) {
      memberSymbol.Report(BINARY_CONVERTER_INVALID_TYPE_RULE);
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
}
