using System.Linq;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class ScalingAndByteLengthValidator
    : IContainerValidator, IValueMemberValidator {
  public static readonly Rule BYTES_PER_UNIT_MUST_BE_POSITIVE_RULE
      = new(
          "BytesPerUnit must be at least 1",
          "Member '{0}' specifies BytesPerUnit = 0, which is invalid; BytesPerUnit must be at least 1.");

  public static readonly Rule ALIGN_MUST_BE_POSITIVE_RULE
      = new(
          "Alignment must be at least 1",
          "Member or container '{0}' specifies alignment 0, which is invalid; alignment must be at least 1.");

  public static readonly Rule ELEMENT_ALIGN_REQUIRES_SEQUENCE_RULE
      = new(
          "[ElementAlignStart]/[ElementAlignEnd] requires a sequence member",
          "Member '{0}' uses [ElementAlignStart] or [ElementAlignEnd], which is only valid on sequence members (use [AlignStart]/[AlignEnd] on non-sequence members).");

  public static readonly Rule IMMEDIATE_INTEGER_TYPE_UNDEFINED_RULE
      = new(
          "Immediate IntegerType cannot be Undefined",
          "Member '{0}' specifies IntegerType.Undefined on a length, size, or pointer attribute.");

  public static readonly Rule SCOPED_SIZE_CONST_CANNOT_SCALE_OR_BIAS_RULE
      = new(
          "Const ScopedSize cannot specify BytesPerUnit or IncludedHeaderBytes",
          "Member '{0}' uses a constant [ScopedSize], which cannot combine with BytesPerUnit or IncludedHeaderBytes.");

  public static readonly Rule BYTE_LENGTH_REQUIRES_FIXED_ELEMENT_SIZE_RULE
      = new(
          "ByteLength sequence requires fixed-size elements",
          "Member '{0}' uses [SequenceByteCount] / [RSequenceByteCount] / [WSequenceByteCountOf], which requires an inline sequence whose element type has a fixed byte size.");

  public static readonly Rule CONST_BYTE_LENGTH_MUST_BE_DIVISIBLE_BY_ELEMENT_SIZE_RULE
      = new(
          "Const ByteLength must be a multiple of element byte size",
          "Member '{0}' specifies a constant [SequenceByteCount] that is not evenly divisible by the element byte size.");

  public static readonly Rule VARIABLE_LENGTH_INTEGER_NOT_SUPPORTED_FOR_PATCH_OR_POINTER_RULE
      = new(
          "Variable-length integer cannot be used for delayed fixup, ScopedSize, or element pointers",
          "Member '{0}' cannot use ULeb128, SLeb128, Vlq, ZigZag32, or ZigZag64 for delayed pointer/size placeholders, [ScopedSize], or [PointersToElements].");

  public void Validate(IBetterSymbol<Microsoft.CodeAnalysis.INamedTypeSymbol> containerSymbol) {
    if (containerSymbol.GetAttribute<AlignEndAttribute>() is {
            Method: AlignSourceType.Const,
            ConstAlign: 0
        }) {
      containerSymbol.Report(ALIGN_MUST_BE_POSITIVE_RULE);
    }
  }

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (memberTypeInfo?.Kind != SchemaTypeKind.SEQUENCE &&
        (memberSymbol.HasAttribute<ElementAlignStartAttribute>() ||
         memberSymbol.HasAttribute<ElementAlignEndAttribute>())) {
      memberSymbol.Report(ELEMENT_ALIGN_REQUIRES_SEQUENCE_RULE);
    }

    if (valueMember.AlignStart is {
            Method: AlignSourceType.Const,
            ConstAlign: 0
        } ||
        valueMember.AlignEnd is {
            Method: AlignSourceType.Const,
            ConstAlign: 0
        } ||
        (valueMember.MemberType as ISequenceMemberType)?.ElementAlignStart is {
            Method: AlignSourceType.Const,
            ConstAlign: 0
        } ||
        (valueMember.MemberType as ISequenceMemberType)?.ElementAlignEnd is {
            Method: AlignSourceType.Const,
            ConstAlign: 0
        }) {
      memberSymbol.Report(ALIGN_MUST_BE_POSITIVE_RULE);
    }

    var hasUndefinedImmediateType =
        (boundAttributes.GetSequenceLength() is {
             Method: SequenceCountType.ImmediateValue,
             LengthType: IntegerType.Undefined
         } &&
         valueMember.MemberType is not ISequenceMemberType {
             LengthWidthChain: not null
         } &&
         valueMember.MemberType is not ISequenceMemberType {
             HasInvalidLengthWidth: true
         } &&
         !HasTypeSyntax_(memberSymbol,
                         typeof(ElementCountAttribute),
                         typeof(SequenceByteCountAttribute))) ||
        (boundAttributes.GetStringLength() is {
             Method: StringCountType.ImmediateValue,
             ImmediateLengthType: IntegerType.Undefined
         } &&
         !HasTypeSyntax_(memberSymbol,
                         typeof(CharCountAttribute),
                         typeof(StringByteCountAttribute))) ||
        (valueMember.ScopedSize is {
             Method: ScopedSizeType.ImmediateValue,
             SizeType: IntegerType.Undefined
         } &&
         !HasTypeSyntax_(memberSymbol, typeof(ScopedSizeAttribute))) ||
        (valueMember.MemberType is ISequenceMemberType {
            PointersToElements.PointerType: IntegerType.Undefined
        } &&
         !HasTypeSyntax_(memberSymbol,
                         typeof(PointersToElementsAttribute),
                         typeof(PointersToElementsOrNullAttribute),
                         typeof(RPointersToElementsAttribute),
                         typeof(RPointersToElementsOrNullAttribute)));
    if (hasUndefinedImmediateType) {
      memberSymbol.Report(IMMEDIATE_INTEGER_TYPE_UNDEFINED_RULE);
    }

    var hasZeroBytesPerUnit =
        (valueMember.Offset?.BytesPerUnit == 0) ||
        (valueMember.ScopedSize?.BytesPerUnit == 0) ||
        (valueMember.MemberType is IIntegerMemberType intMem &&
         (intMem.PointerToAttribute?.BytesPerUnit == 0 ||
          intMem.KeyedPointer?.BytesPerUnit == 0 ||
          intMem.SizeOfMemberBytesPerUnit == 0 ||
          intMem.SizeOfStreamBytesPerUnit == 0 ||
          intMem.SizeOfBasePositionScopeBytesPerUnit == 0)) ||
        (valueMember.MemberType is ISequenceMemberType {
            PointersToElements.BytesPerUnit: 0
        }) ||
        (valueMember.MemberType is ISequenceMemberType {
            ScopedToNextOffset.BytesPerUnit: 0
        }) ||
        (valueMember.MemberType is ISequenceMemberType {
            NextOffset.BytesPerUnit: 0
        });
    if (hasZeroBytesPerUnit) {
      memberSymbol.Report(BYTES_PER_UNIT_MUST_BE_POSITIVE_RULE);
    }

    if (valueMember.ScopedSize is {
            Method: ScopedSizeType.ConstSize
        } constScopedSize &&
        (constScopedSize.BytesPerUnit != 1 ||
         constScopedSize.IncludedHeaderBytes != 0)) {
      memberSymbol.Report(SCOPED_SIZE_CONST_CANNOT_SCALE_OR_BIAS_RULE);
    }

    if (valueMember.MemberType is ISequenceMemberType {
            IsByteLength: true
        } byteLengthSeq) {
      var hasValidElemSize =
          byteLengthSeq.PointersToElements == null &&
          SizeUtil.TryGetSizeOfType(byteLengthSeq.ElementType, out var elemSize) &&
          elemSize > 0;
      if (!hasValidElemSize) {
        memberSymbol.Report(BYTE_LENGTH_REQUIRES_FIXED_ELEMENT_SIZE_RULE);
      } else if (byteLengthSeq.LengthSourceType == SequenceCountType.ConstLength &&
                 SizeUtil.TryGetSizeOfType(byteLengthSeq.ElementType, out var fixedElemSize) &&
                 byteLengthSeq.ConstLength % (uint) fixedElemSize != 0) {
        memberSymbol.Report(CONST_BYTE_LENGTH_MUST_BE_DIVISIBLE_BY_ELEMENT_SIZE_RULE);
      }
    } else if (valueMember.MemberType is ISequenceMemberType {
                   ElementType: ISequenceMemberType { IsByteLength: true } innerByteLengthSeq
               }) {
      var hasValidInnerElemSize =
          SizeUtil.TryGetSizeOfType(innerByteLengthSeq.ElementType, out var innerElemSize) &&
          innerElemSize > 0;
      if (!hasValidInnerElemSize) {
        memberSymbol.Report(BYTE_LENGTH_REQUIRES_FIXED_ELEMENT_SIZE_RULE);
      }
    }

    var isParallelSeq = memberTypeInfo is ISequenceTypeInfo;
    if (boundAttributes.GetLengthOfSequences().Any(
            l => l.IsByteLength &&
                 l.OtherMember.IsSequence &&
                 (isParallelSeq
                     ? l.OtherMember.InnerFixedElementByteSize is null or <= 0
                     : (l.OtherMember.HasPointersToElements ||
                        l.OtherMember.FixedElementByteSize is null or <= 0)))) {
      memberSymbol.Report(BYTE_LENGTH_REQUIRES_FIXED_ELEMENT_SIZE_RULE);
    }

    static bool IsVarLen(IntegerType t)
      => t is IntegerType.ULeb128
           or IntegerType.SLeb128
           or IntegerType.Vlq
           or IntegerType.ZigZag32
           or IntegerType.ZigZag64;

    var hasVarLenPatch =
        (valueMember.ScopedSize is {
             Method: ScopedSizeType.ImmediateValue,
             SizeType: var st
         } && IsVarLen(st)) ||
        (valueMember.MemberType is ISequenceMemberType {
            PointersToElements: { PointerType: var pt }
        } && IsVarLen(pt)) ||
        (valueMember.MemberType is IIntegerMemberType {
             UseAltFormat: true,
             AltFormat: var altFmt
         } patchedInt &&
         (patchedInt.SizeOfStream ||
          patchedInt.SizeOfBasePositionScope ||
          patchedInt.AccessChainToSizeOf != null ||
          patchedInt.PointerToAttribute != null ||
          patchedInt.KeyedPointer != null ||
          patchedInt.Checksum != null) &&
         IsVarLen(altFmt.AsIntegerType())) ||
        (valueMember.MemberType is ISequenceMemberType {
            ElementType: IIntegerMemberType {
                UseAltFormat: true,
                AltFormat: var elemAltFmt,
                PointerToAttribute: not null
            }
        } && IsVarLen(elemAltFmt.AsIntegerType()));
    if (hasVarLenPatch) {
      memberSymbol.Report(
          VARIABLE_LENGTH_INTEGER_NOT_SUPPORTED_FOR_PATCH_OR_POINTER_RULE);
    }
  }

  private static bool HasTypeSyntax_(
      IBetterSymbol memberSymbol,
      params System.Type[] attributeTypes)
    => memberSymbol.Symbol.GetAttributes().Any(a =>
           a.AttributeClass is { } cls &&
           attributeTypes.Any(t => cls.IsAttribute(t)) &&
           WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(a, out _));
}

