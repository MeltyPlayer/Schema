using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class ScopedToNextOffsetValidator : IValueMemberValidator {
  public static readonly Rule
      SCOPED_TO_NEXT_OFFSET_REQUIRES_SEQUENCE_RULE
          = new(
              $"{nameof(RScopedToNextOffsetAttribute)} can only be used on sequences",
              $"Member '{{0}}' is not a sequence, so it cannot use [{nameof(RScopedToNextOffsetAttribute)}].");

  public static readonly Rule
      SCOPED_TO_NEXT_OFFSET_UNSUPPORTED_SEQUENCE_RULE
          = new(
              $"{nameof(RScopedToNextOffsetAttribute)} is not supported on ISchemaSequence or multi-dimensional sequences",
              $"Member '{{0}}' uses an unsupported sequence kind for [{nameof(RScopedToNextOffsetAttribute)}].");

  public static readonly Rule
      SCOPED_TO_NEXT_OFFSET_INCOMPATIBLE_ATTRIBUTES_RULE
          = new(
              $"{nameof(RScopedToNextOffsetAttribute)} cannot combine with pointer, scoped-size, or until attributes",
              $"Member '{{0}}' cannot combine [{nameof(RScopedToNextOffsetAttribute)}] with [RAtPointer*], [ScopedSize], [RScopedSize], [RUntilEof], [UntilSentinel], or [UntilPredicate].");

  public static readonly Rule
      SCOPED_TO_NEXT_OFFSET_INVALID_OFFSETS_MEMBER_RULE
          = new(
              $"{nameof(RScopedToNextOffsetAttribute)} offsets member must be an earlier sequence of non-nullable integers",
              $"Member '{{0}}' specifies an offsets table in [{nameof(RScopedToNextOffsetAttribute)}] that does not resolve to an earlier non-nullable integer sequence.");

  public static readonly Rule
      SCOPED_TO_NEXT_OFFSET_CANNOT_COMBINE_END_MODES_RULE
          = new(
              $"{nameof(RScopedToNextOffsetAttribute)} cannot specify both EndOffset and TotalSize",
              $"Member '{{0}}' specifies both EndOffset and TotalSize on [{nameof(RScopedToNextOffsetAttribute)}]. Use at most one.");

  public static readonly Rule
      SCOPED_TO_NEXT_OFFSET_INVALID_END_MEMBER_RULE
          = new(
              $"{nameof(RScopedToNextOffsetAttribute)} EndOffset/TotalSize must be a non-nullable integer",
              $"Member '{{0}}' specifies an EndOffset or TotalSize member in [{nameof(RScopedToNextOffsetAttribute)}] that must resolve to an earlier non-nullable integer.");

  public static readonly Rule
      SCOPED_TO_NEXT_OFFSET_INVALID_SIBLING_OFFSET_RULE
          = new(
              $"{nameof(RScopedToNextOffsetAttribute)} SiblingOffsets entries must resolve to earlier integers or integer sequences",
              $"Member '{{0}}' specifies a SiblingOffsets entry in [{nameof(RScopedToNextOffsetAttribute)}] that must resolve to an earlier non-nullable integer or 1D integer sequence.");

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var attr = memberSymbol.GetAttribute<RScopedToNextOffsetAttribute>();
    if (attr == null) {
      return;
    }

    if (memberTypeInfo is not ISequenceTypeInfo seqInfo ||
        valueMember.MemberType is not ISequenceMemberType seqMemberType) {
      memberSymbol.Report(SCOPED_TO_NEXT_OFFSET_REQUIRES_SEQUENCE_RULE);
      return;
    }

    if (seqInfo.SequenceType.IsISequence() || seqInfo.ArrayRank > 1) {
      memberSymbol.Report(SCOPED_TO_NEXT_OFFSET_UNSUPPORTED_SEQUENCE_RULE);
    }

    if (memberSymbol.HasAttribute<RAtPointerAttribute>() ||
        memberSymbol.HasAttribute<RAtPointerOrNullAttribute>() ||
        memberSymbol.HasAttribute<ScopedSizeAttribute>() ||
        memberSymbol.HasAttribute<RScopedSizeAttribute>() ||
        memberSymbol.HasAttribute<RUntilEofAttribute>() ||
        memberSymbol.HasAttribute<UntilSentinelAttribute>() ||
        memberSymbol.HasAttribute<UntilPredicateAttribute>()) {
      memberSymbol.Report(SCOPED_TO_NEXT_OFFSET_INCOMPATIBLE_ATTRIBUTES_RULE);
    }

    var containerSymbol =
        memberSymbol.SymbolCache.FromType(memberSymbol.Symbol.ContainingType);
    if (!SymbolTypeUtil.TryGetMemberRelativeToAnother(
            memberSymbol,
            containerSymbol,
            attr.OffsetsMemberName,
            memberSymbol.Name,
            assertOrder: true,
            out _,
            out _,
            out var offsetsTypeInfo) ||
        !IsValidIntegerSequence_(offsetsTypeInfo)) {
      memberSymbol.Report(SCOPED_TO_NEXT_OFFSET_INVALID_OFFSETS_MEMBER_RULE);
    }

    if (attr.SiblingOffsets is { Length: > 0 } siblings) {
      foreach (var sib in siblings) {
        if (string.IsNullOrWhiteSpace(sib) ||
            !SymbolTypeUtil.TryGetMemberRelativeToAnother(
                memberSymbol,
                containerSymbol,
                sib,
                memberSymbol.Name,
                assertOrder: true,
                out _,
                out _,
                out var sibTypeInfo) ||
            (!IsValidScalarInteger_(sibTypeInfo) &&
             !IsValidIntegerSequence_(sibTypeInfo))) {
          memberSymbol.Report(SCOPED_TO_NEXT_OFFSET_INVALID_SIBLING_OFFSET_RULE);
          break;
        }
      }
    }

    if (!string.IsNullOrWhiteSpace(attr.EndOffset) &&
        !string.IsNullOrWhiteSpace(attr.TotalSize)) {
      memberSymbol.Report(SCOPED_TO_NEXT_OFFSET_CANNOT_COMBINE_END_MODES_RULE);
      return;
    }

    var endMemberName = !string.IsNullOrWhiteSpace(attr.EndOffset)
        ? attr.EndOffset!
        : !string.IsNullOrWhiteSpace(attr.TotalSize)
            ? attr.TotalSize!
            : null;
    if (endMemberName != null &&
        (!SymbolTypeUtil.TryGetMemberRelativeToAnother(
             memberSymbol,
             containerSymbol,
             endMemberName,
             memberSymbol.Name,
             assertOrder: true,
             out _,
             out _,
             out var endTypeInfo) ||
         !IsValidScalarInteger_(endTypeInfo))) {
      memberSymbol.Report(SCOPED_TO_NEXT_OFFSET_INVALID_END_MEMBER_RULE);
    }
  }

  private static bool IsValidScalarInteger_(ITypeInfo? typeInfo)
    => typeInfo is IIntegerTypeInfo {
           IntegerType: not IntegerType.Undefined,
           IsNullable: false
       };

  private static bool IsValidIntegerSequence_(ITypeInfo? typeInfo)
    => typeInfo is ISequenceTypeInfo {
           SequenceType: SequenceType.MUTABLE_ARRAY
                      or SequenceType.IMMUTABLE_ARRAY
                      or SequenceType.MUTABLE_LIST
                      or SequenceType.READ_ONLY_LIST
                      or SequenceType.MEMORY
                      or SequenceType.READ_ONLY_MEMORY,
           ArrayRank: 1,
           IsNullable: false,
           ElementTypeInfo: IIntegerTypeInfo {
               IntegerType: not IntegerType.Undefined,
               IsNullable: false
           }
       };
}

