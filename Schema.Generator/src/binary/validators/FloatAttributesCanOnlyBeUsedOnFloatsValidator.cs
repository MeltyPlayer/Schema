using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class FloatAttributesCanOnlyBeUsedOnFloatsValidator : IValueMemberValidator {
  public static readonly Rule FIXED_POINT_CAN_ONLY_BE_USED_ON_FLOATS_RULE
      = new(
          $"{nameof(FixedPointAttribute)} can only be used on floats",
          $"Member '{{0}}' is not a float, so it cannot have a {nameof(FixedPointAttribute)}.");

  public static readonly Rule COLUMN_MAJOR_CAN_ONLY_BE_USED_ON_MATRICES_RULE
      = new(
          $"{nameof(ColumnMajorAttribute)} can only be used on Matrix4x4 or Matrix3x2",
          $"Member '{{0}}' is not a Matrix4x4 or Matrix3x2 (or sequence thereof), so it cannot have {nameof(ColumnMajorAttribute)}.");

  public static readonly Rule INVALID_NUMBER_FORMAT_RULE
      = new(
          $"Invalid {nameof(NumberFormatAttribute)}",
          $"Member '{{0}}' specifies NumberType.Undefined in {nameof(NumberFormatAttribute)}.");

  public static readonly Rule VECTOR_NUMBER_FORMAT_CANNOT_BE_VARIABLE_WIDTH_RULE
      = new(
          $"Variable-width {nameof(NumberFormatAttribute)} is not supported on vectors or quaternions",
          $"Member '{{0}}' specifies variable-width NumberType '{{1}}' in {nameof(NumberFormatAttribute)}, which is not supported on vector or quaternion types.");

  public static readonly Rule INVALID_DYNAMIC_NUMBER_FORMAT_MEMBER_RULE
      = new(
          $"Invalid runtime format member for {nameof(NumberFormatAttribute)}",
          $"Member '{{0}}' specifies a format member on {nameof(NumberFormatAttribute)} that was not found, appears later, or does not have type {nameof(NumberType)}.");

  public static readonly Rule DYNAMIC_NUMBER_FORMAT_CANNOT_USE_FIXED_POINT_RULE
      = new(
          $"Runtime {nameof(NumberFormatAttribute)} cannot combine with {nameof(FixedPointAttribute)}",
          $"Member '{{0}}' cannot combine runtime {nameof(NumberFormatAttribute)} with {nameof(FixedPointAttribute)}.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? typeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var hasTypeSyntaxNumFormat =
        memberSymbol.Symbol
                    .GetAttributeData<NumberFormatAttribute>()
                    .Any(a => WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
                             a,
                             out _));
    if (!hasTypeSyntaxNumFormat &&
        memberSymbol.GetAttribute<NumberFormatAttribute>() is {
            NumberType: NumberType.Undefined,
            FormatMemberName: null,
        }) {
      memberSymbol.Report(INVALID_NUMBER_FORMAT_RULE);
    }

    var unwrappedType = valueMember.MemberType;
    while (unwrappedType is ISequenceMemberType seqMember) {
      unwrappedType = seqMember.ElementType;
    }

    if (unwrappedType is IPrimitiveMemberType { HasInvalidDynamicFormatNumber: true } ||
        unwrappedType is IKnownStructMemberType { HasInvalidDynamicFormatNumber: true }) {
      memberSymbol.Report(INVALID_DYNAMIC_NUMBER_FORMAT_MEMBER_RULE);
    }

    if (unwrappedType is IFloatMemberType {
            DynamicFormatNumberChain: not null,
            FixedPoint: not null,
        }) {
      memberSymbol.Report(DYNAMIC_NUMBER_FORMAT_CANNOT_USE_FIXED_POINT_RULE);
    }

    if (memberSymbol.GetAttribute<NumberFormatAttribute>() is {
            NumberType: var vecNumType and not NumberType.Undefined
        }) {
      var formatTargetSymbol = typeInfo is ISequenceTypeInfo seqInfoForNum
          ? seqInfoForNum.ElementTypeInfo.TypeSymbol
          : typeInfo?.TypeSymbol;
      if (formatTargetSymbol != null &&
          MemberReferenceUtil.IsKnownStruct(formatTargetSymbol, out var formatKs) &&
          SchemaTypeSpec.TryGetKnownStructComponentCount(formatKs, out _) &&
          SchemaTypeSpec.Get(vecNumType).ByteSize == null) {
        memberSymbol.ReportDiagnosticModel(
            DiagnosticModel.Create(
                VECTOR_NUMBER_FORMAT_CANNOT_BE_VARIABLE_WIDTH_RULE.DiagnosticDescriptor,
                memberSymbol.Symbol.Locations.FirstOrDefault(),
                memberSymbol.Name,
                vecNumType.ToString()));
      }
    }

    if (memberSymbol.HasAttribute<ColumnMajorAttribute>()) {
      var targetTypeSymbol = typeInfo is ISequenceTypeInfo seqInfo
          ? seqInfo.ElementTypeInfo.TypeSymbol
          : typeInfo?.TypeSymbol;
      var isMatrix = targetTypeSymbol != null &&
                     MemberReferenceUtil.IsKnownStruct(
                         targetTypeSymbol,
                         out var ks) &&
                     ks is KnownStruct.MATRIX4X4 or KnownStruct.MATRIX3X2;
      if (!isMatrix) {
        memberSymbol.Report(COLUMN_MAJOR_CAN_ONLY_BE_USED_ON_MATRICES_RULE);
      }
    }

    if (typeInfo?.Kind == SchemaTypeKind.FLOAT ||
        typeInfo is ISequenceTypeInfo {
            ElementTypeInfo.Kind: SchemaTypeKind.FLOAT
        }) {
      return;
    }

    if (memberSymbol.HasAttribute<FixedPointAttribute>()) {
      memberSymbol.Report(FIXED_POINT_CAN_ONLY_BE_USED_ON_FLOATS_RULE);
    }
  }
}