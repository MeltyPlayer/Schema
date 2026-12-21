using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class NextOffsetValidator : IValueMemberValidator {
  public static readonly Rule
      NEXT_OFFSET_REQUIRES_SEQUENCE_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} can only be used on sequences",
              $"Member '{{0}}' is not a sequence, so it cannot use [{nameof(RNextOffsetAttribute)}].");

  public static readonly Rule
      NEXT_OFFSET_UNSUPPORTED_SEQUENCE_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} is not supported on fixed-size, read-only, ISchemaSequence, or multi-dimensional sequences",
              $"Member '{{0}}' uses an unsupported sequence kind for [{nameof(RNextOffsetAttribute)}]. Use a resizable array, List<T>, ImmutableArray<T>, Memory<T>, or ReadOnlyMemory<T> without a constant array length.");

  public static readonly Rule
      NEXT_OFFSET_NOT_ALLOWED_ON_CONVERTIBLE_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} is only supported on read-only types",
              $"Member '{{0}}' uses [{nameof(RNextOffsetAttribute)}] on an IBinarySerializable/IBinaryConvertible container without a manual Write method.");

  public static readonly Rule
      NEXT_OFFSET_INCOMPATIBLE_ATTRIBUTES_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} cannot combine with incompatible sequence attributes",
              $"Member '{{0}}' cannot combine [{nameof(RNextOffsetAttribute)}] with [PointersToElements*], [RPointersToElements*], [UntilSentinel], [UntilPredicate], [RUntilEof], [RScopedToNextOffset], [SwitchOnElements], [ElementAlignStart], [ElementAlignEnd], [StructOfArrays], [SequenceByteCount], or [RSequenceByteCount].");

  public static readonly Rule
      NEXT_OFFSET_INVALID_ELEMENT_TYPE_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} requires a [BinarySchema] or IBinaryDeserializable element type",
              $"Member '{{0}}' uses [{nameof(RNextOffsetAttribute)}] with an unsupported element type (must be a concrete non-[BitFieldSchema] [BinarySchema] or IBinaryDeserializable type).");

  public static readonly Rule
      NEXT_OFFSET_MEMBER_NOT_FOUND_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} nextOffsetMemberName was not found on element type",
              $"Member '{{0}}' specifies a nextOffsetMemberName in [{nameof(RNextOffsetAttribute)}] that was not found on the element type.");

  public static readonly Rule
      NEXT_OFFSET_MEMBER_INACCESSIBLE_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} nextOffsetMemberName is not accessible",
              $"Member '{{0}}' specifies a nextOffsetMemberName in [{nameof(RNextOffsetAttribute)}] that is not accessible from the containing type.");

  public static readonly Rule
      NEXT_OFFSET_MEMBER_MUST_BE_INTEGER_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} nextOffsetMemberName must be a non-nullable integer",
              $"Member '{{0}}' specifies a nextOffsetMemberName in [{nameof(RNextOffsetAttribute)}] that must have a non-nullable integer type.");

  public static readonly Rule
      NEXT_OFFSET_CANNOT_COMBINE_BASE_MODES_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} cannot combine Base, SelfRelative, and FromEnd",
              $"Member '{{0}}' specifies multiple base-offset modes (Base, SelfRelative, FromEnd) on [{nameof(RNextOffsetAttribute)}]; use at most one.");

  public static readonly Rule
      NEXT_OFFSET_INVALID_BASE_MEMBER_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} Base must resolve to an earlier non-nullable integer member",
              $"Member '{{0}}' specifies a Base member in [{nameof(RNextOffsetAttribute)}] that does not resolve to an earlier non-nullable integer member.");

  public static readonly Rule
      NEXT_OFFSET_CANNOT_USE_PARENT_BASE_IN_READ_NEW_RULE
          = new(
              $"{nameof(RNextOffsetAttribute)} Base cannot traverse Parent in ReadNew containers",
              $"Member '{{0}}' specifies a Parent-qualified Base member on [{nameof(RNextOffsetAttribute)}] in an immutable/init-only ReadNew container.");

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? memberTypeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    var attr = memberSymbol.GetAttribute<RNextOffsetAttribute>();
    if (attr == null) {
      return;
    }

    if (memberTypeInfo is not ISequenceTypeInfo seqInfo ||
        valueMember.MemberType is not ISequenceMemberType seqMemberType) {
      memberSymbol.Report(NEXT_OFFSET_REQUIRES_SEQUENCE_RULE);
      return;
    }

    if (seqInfo.IsLengthConst ||
        seqInfo.ArrayRank > 1 ||
        seqInfo.SequenceType.IsISequence() ||
        seqInfo.SequenceType is SequenceType.READ_ONLY_LIST or SequenceType.READ_ONLY_SEQUENCE) {
      memberSymbol.Report(NEXT_OFFSET_UNSUPPORTED_SEQUENCE_RULE);
    }

    var containerTypeSymbol = memberSymbol.Symbol.ContainingType;
    var needsWrite =
        containerTypeSymbol.Implements<IBinarySerializable>() &&
        containerTypeSymbol.MemberNames.All(m => m != "Write");
    if (needsWrite) {
      memberSymbol.Report(NEXT_OFFSET_NOT_ALLOWED_ON_CONVERTIBLE_RULE);
    }

    if (memberSymbol.HasAttribute<PointersToElementsAttribute>() ||
        memberSymbol.HasAttribute<PointersToElementsOrNullAttribute>() ||
        memberSymbol.HasAttribute<RPointersToElementsAttribute>() ||
        memberSymbol.HasAttribute<RPointersToElementsOrNullAttribute>() ||
        memberSymbol.HasAttribute<UntilSentinelAttribute>() ||
        memberSymbol.HasAttribute<UntilPredicateAttribute>() ||
        memberSymbol.HasAttribute<RUntilEofAttribute>() ||
        memberSymbol.HasAttribute<RScopedToNextOffsetAttribute>() ||
        memberSymbol.HasAttribute<SwitchOnElementsAttribute>() ||
        memberSymbol.HasAttribute<ElementAlignStartAttribute>() ||
        memberSymbol.HasAttribute<ElementAlignEndAttribute>() ||
        memberSymbol.HasAttribute<StructOfArraysAttribute>() ||
        memberSymbol.HasAttribute<SequenceByteCountAttribute>() ||
        memberSymbol.HasAttribute<RSequenceByteCountAttribute>()) {
      memberSymbol.Report(NEXT_OFFSET_INCOMPATIBLE_ATTRIBUTES_RULE);
    }

    var nextOffsetMemberName = NextOffsetHelper.GetNextOffsetMemberName(memberSymbol);
    NextOffsetHelper.TryResolveNextOffsetMember(
        containerTypeSymbol,
        seqInfo.ElementTypeInfo.TypeSymbol,
        nextOffsetMemberName,
        out _,
        out _,
        out var memberStatus);
    switch (memberStatus) {
      case NextOffsetMemberStatus.INVALID_ELEMENT_TYPE:
        memberSymbol.Report(NEXT_OFFSET_INVALID_ELEMENT_TYPE_RULE);
        break;
      case NextOffsetMemberStatus.NOT_FOUND:
        memberSymbol.Report(NEXT_OFFSET_MEMBER_NOT_FOUND_RULE);
        break;
      case NextOffsetMemberStatus.INACCESSIBLE:
        memberSymbol.Report(NEXT_OFFSET_MEMBER_INACCESSIBLE_RULE);
        break;
      case NextOffsetMemberStatus.NOT_INTEGER:
        memberSymbol.Report(NEXT_OFFSET_MEMBER_MUST_BE_INTEGER_RULE);
        break;
    }

    var modeCount =
        (!string.IsNullOrWhiteSpace(attr.Base) ? 1 : 0) +
        (attr.SelfRelative ? 1 : 0) +
        (attr.FromEnd ? 1 : 0);
    if (modeCount > 1) {
      memberSymbol.Report(NEXT_OFFSET_CANNOT_COMBINE_BASE_MODES_RULE);
    }

    if (!string.IsNullOrWhiteSpace(attr.Base)) {
      var containerBetterSymbol =
          memberSymbol.SymbolCache.FromType(containerTypeSymbol);
      if (!AccessChainUtil.TryGetAccessChainForRelativeMember(
              memberSymbol,
              containerBetterSymbol,
              attr.Base!,
              memberSymbol.Name,
              assertOrder: true,
              assertAllUseSchema: false,
              out var baseChain,
              out _,
              out _,
              out var baseTypeInfo) ||
          baseTypeInfo is not IIntegerTypeInfo {
              IntegerType: not IntegerType.Undefined,
              IsNullable: false
          }) {
        memberSymbol.Report(NEXT_OFFSET_INVALID_BASE_MEMBER_RULE);
      } else if (baseChain.ParentScopeHops > 0 &&
                 ReadNewParser.AnalyzePreMemberParse(containerTypeSymbol).UsesReadNewConstruction) {
        memberSymbol.Report(NEXT_OFFSET_CANNOT_USE_PARENT_BASE_IN_READ_NEW_RULE);
      }
    }
  }
}

