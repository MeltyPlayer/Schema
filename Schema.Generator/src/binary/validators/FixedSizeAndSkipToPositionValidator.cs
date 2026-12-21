using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.binary.steps;
using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class FixedSizeAndSkipToPositionValidator
    : IContainerValidator, IValueMemberValidator {
  public static readonly Rule FIXED_SIZE_CANNOT_BE_ON_ABSTRACT_TYPE_RULE
      = new(
          $"[{nameof(FixedSizeAttribute)}] cannot be used on abstract types",
          $"Container '{{0}}' is abstract and cannot use [{nameof(FixedSizeAttribute)}]. Only concrete leaf containers may specify a fixed size.");

  public static readonly Rule CANNOT_INHERIT_FROM_FIXED_SIZE_TYPE_RULE
      = new(
          $"Cannot inherit from a [{nameof(FixedSizeAttribute)}] container",
          $"Container '{{0}}' inherits from a base type with [{nameof(FixedSizeAttribute)}], which is not supported.");

  public static readonly Rule FIXED_SIZE_CANNOT_COMBINE_WITH_END_MODIFIERS_RULE
      = new(
          $"[{nameof(FixedSizeAttribute)}] cannot combine with [{nameof(PadEndAttribute)}], [{nameof(AlignEndAttribute)}], or [{nameof(ChunksAttribute)}]",
          $"Container '{{0}}' cannot combine [{nameof(FixedSizeAttribute)}] with [{nameof(PadEndAttribute)}], [{nameof(AlignEndAttribute)}], or [{nameof(ChunksAttribute)}].");

  public static readonly Rule FIXED_SIZE_SMALLER_THAN_MEMBERS_RULE
      = new(
          $"[{nameof(FixedSizeAttribute)}] is smaller than container layout",
          $"Container or member '{{0}}' declares [{nameof(FixedSizeAttribute)}]({{1}}), but its content already requires at least {{2}} bytes.");

  public static readonly Rule FIXED_SIZE_INVALID_ALIGN_END_RULE
      = new(
          $"[{nameof(FixedSizeAttribute)}] AlignEnd must be a power of 2",
          $"'{{0}}' uses [{nameof(FixedSizeAttribute)}] with an AlignEnd that is not a power of 2.");

  public static readonly Rule FIXED_SIZE_CANNOT_COMBINE_WITH_RPOSITION_RULE
      = new(
          $"[{nameof(FixedSizeAttribute)}] cannot combine with [{nameof(RPositionAttribute)}]",
          $"Member '{{0}}' cannot combine [{nameof(FixedSizeAttribute)}] with [{nameof(RPositionAttribute)}].");

  public static readonly Rule DYNAMIC_FRAME_TARGET_MUST_BE_INTEGER_RULE
      = new(
          $"Dynamic [{nameof(FixedSizeAttribute)}]/[{nameof(SkipToPositionAttribute)}] target must be a non-nullable integer",
          $"'{{0}}' uses a dynamic frame size or skip offset that must resolve to a non-empty, non-nullable integer member.");

  public static readonly Rule DYNAMIC_FRAME_CANNOT_REFERENCE_WRITE_COMPUTED_RULE
      = new(
          $"Dynamic [{nameof(FixedSizeAttribute)}]/[{nameof(SkipToPositionAttribute)}] cannot reference write-computed member",
          $"'{{0}}' on an {nameof(IBinarySerializable)}/{nameof(IBinaryConvertible)} container cannot reference a write-computed or deferred member.");

  public static readonly Rule DYNAMIC_FRAME_CANNOT_USE_PARENT_IN_READ_NEW_RULE
      = new(
          $"Dynamic [{nameof(FixedSizeAttribute)}]/[{nameof(SkipToPositionAttribute)}] cannot reference Parent in ReadNew type",
          $"'{{0}}' uses ReadNew construction and cannot reference Parent.* from [{nameof(FixedSizeAttribute)}] or [{nameof(SkipToPositionAttribute)}].");

  public static readonly Rule SKIP_TO_POSITION_MUST_BE_NON_NEGATIVE_RULE
      = new(
          $"[{nameof(SkipToPositionAttribute)}] offset must be non-negative",
          $"Member '{{0}}' uses [{nameof(SkipToPositionAttribute)}] with a negative byte position.");

  public static readonly Rule SKIP_TO_POSITION_CANNOT_COMBINE_WITH_PAD_START_RULE
      = new(
          $"[{nameof(SkipToPositionAttribute)}] cannot combine with [{nameof(PadStartAttribute)}]",
          $"Member '{{0}}' cannot combine [{nameof(SkipToPositionAttribute)}] with [{nameof(PadStartAttribute)}].");

  public static readonly Rule SKIP_TO_POSITION_CANNOT_COMBINE_WITH_OFFSET_OR_QUEUE_RULE
      = new(
          $"[{nameof(SkipToPositionAttribute)}] cannot combine with pointer or deferred attributes",
          $"Member '{{0}}' cannot combine [{nameof(SkipToPositionAttribute)}] with [{nameof(RAtPointerAttribute)}], [{nameof(RAtPointerOrNullAttribute)}], or [{nameof(WDeferToAttribute)}].");

  public static readonly Rule SKIP_TO_POSITION_OVERLAPS_PRECEDING_MEMBERS_RULE
      = new(
          $"[{nameof(SkipToPositionAttribute)}] target precedes minimum preceding size",
          $"Member '{{0}}' uses [{nameof(SkipToPositionAttribute)}]({{1}}), but preceding members already require at least {{2}} bytes.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var typedSymbol = containerSymbol.TypedSymbol;
    if (typedSymbol.HasAttribute<FixedSizeAttribute>()) {
      if (typedSymbol.IsAbstractClass()) {
        containerSymbol.Report(FIXED_SIZE_CANNOT_BE_ON_ABSTRACT_TYPE_RULE);
      }

      if (typedSymbol.HasAttribute<PadEndAttribute>() ||
          typedSymbol.HasAttribute<AlignEndAttribute>() ||
          typedSymbol.HasAttribute<ChunksAttribute>()) {
        containerSymbol.Report(
            FIXED_SIZE_CANNOT_COMBINE_WITH_END_MODIFIERS_RULE);
      }
    }

    for (var b = typedSymbol.BaseType;
         b != null && b.SpecialType is SpecialType.None;
         b = b.BaseType) {
      if (b.HasAttribute(typeof(FixedSizeAttribute))) {
        containerSymbol.Report(CANNOT_INHERIT_FROM_FIXED_SIZE_TYPE_RULE);
        break;
      }
    }
  }

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? typeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    if (valueMember.FixedSize is { } memberFixedSize) {
      if (valueMember.PadEnd != null || valueMember.AlignEnd != null) {
        memberSymbol.Report(FIXED_SIZE_CANNOT_COMBINE_WITH_END_MODIFIERS_RULE);
      }
      if (valueMember.IsPosition) {
        memberSymbol.Report(FIXED_SIZE_CANNOT_COMBINE_WITH_RPOSITION_RULE);
      }
      if (memberFixedSize.IsInvalidAlignEnd) {
        memberSymbol.Report(FIXED_SIZE_INVALID_ALIGN_END_RULE);
      }
      if (memberFixedSize.IsInvalidDynamicTarget) {
        memberSymbol.Report(DYNAMIC_FRAME_TARGET_MUST_BE_INTEGER_RULE);
      }
      if (memberFixedSize.IsWriteComputedTarget) {
        memberSymbol.Report(DYNAMIC_FRAME_CANNOT_REFERENCE_WRITE_COMPUTED_RULE);
      }
      if (memberFixedSize.IsReadNewParentError) {
        memberSymbol.Report(DYNAMIC_FRAME_CANNOT_USE_PARENT_IN_READ_NEW_RULE);
      }
    }

    if (valueMember.SkipToPosition is not { } skipPos) {
      return;
    }

    if (!skipPos.IsDynamic && skipPos.ConstBytePosition < 0) {
      memberSymbol.Report(SKIP_TO_POSITION_MUST_BE_NON_NEGATIVE_RULE);
    }
    if (skipPos.IsInvalidDynamicTarget) {
      memberSymbol.Report(DYNAMIC_FRAME_TARGET_MUST_BE_INTEGER_RULE);
    }
    if (skipPos.IsWriteComputedTarget) {
      memberSymbol.Report(DYNAMIC_FRAME_CANNOT_REFERENCE_WRITE_COMPUTED_RULE);
    }
    if (skipPos.IsReadNewParentError) {
      memberSymbol.Report(DYNAMIC_FRAME_CANNOT_USE_PARENT_IN_READ_NEW_RULE);
    }

    if (valueMember.PadStart != null) {
      memberSymbol.Report(SKIP_TO_POSITION_CANNOT_COMBINE_WITH_PAD_START_RULE);
    }

    if (valueMember.Offset != null || !valueMember.DeferredKey.IsEmpty) {
      memberSymbol.Report(
          SKIP_TO_POSITION_CANNOT_COMBINE_WITH_OFFSET_OR_QUEUE_RULE);
    }
  }

  internal static void ValidateContainer(
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      IBinarySchemaContainer container) {
    if (container.FixedSize is { } containerFixedSize) {
      if (containerFixedSize.IsInvalidAlignEnd) {
        containerSymbol.Report(FIXED_SIZE_INVALID_ALIGN_END_RULE);
      }
      if (containerFixedSize.IsInvalidDynamicTarget) {
        containerSymbol.Report(DYNAMIC_FRAME_TARGET_MUST_BE_INTEGER_RULE);
      }
      if (containerFixedSize.IsWriteComputedTarget) {
        containerSymbol.Report(DYNAMIC_FRAME_CANNOT_REFERENCE_WRITE_COMPUTED_RULE);
      }
      if (containerFixedSize.IsReadNewParentError) {
        containerSymbol.Report(DYNAMIC_FRAME_CANNOT_USE_PARENT_IN_READ_NEW_RULE);
      }
    }

    var hasAnyFrameAttr =
        container.FixedSize != null ||
        container.Members.Any(
            m => m is ISchemaValueMember { SkipToPosition: not null } or
                      ISchemaValueMember { FixedSize: not null });
    if (!hasAnyFrameAttr) {
      return;
    }

    var steps = container.ToBinarySteps();
    steps.TryToGetMemberOffsetsAndContainerSize(
        out _,
        out _,
        out var minSize,
        out var layoutIssues);

    foreach (var issue in layoutIssues) {
      if (issue.Kind == LayoutIssueKind.SKIP_TO_POSITION_OVERLAP) {
        if (issue.MemberName != null &&
            containerSymbol.TryGetMember(issue.MemberName, out var memSym)) {
          memSym.ReportDiagnosticModel(
              DiagnosticModel.Create(
                  SKIP_TO_POSITION_OVERLAPS_PRECEDING_MEMBERS_RULE.DiagnosticDescriptor,
                  memSym.Symbol.Locations.FirstOrDefault(),
                  memSym.Name,
                  issue.TargetBytes.ToString(),
                  issue.RequiredMinBytes.ToString()));
        } else {
          containerSymbol.ReportDiagnosticModel(
              DiagnosticModel.Create(
                  SKIP_TO_POSITION_OVERLAPS_PRECEDING_MEMBERS_RULE.DiagnosticDescriptor,
                  containerSymbol.Symbol.Locations.FirstOrDefault(),
                  issue.MemberName ?? containerSymbol.Name,
                  issue.TargetBytes.ToString(),
                  issue.RequiredMinBytes.ToString()));
        }
      } else if (issue.Kind == LayoutIssueKind.FIXED_SIZE_OVERFLOW) {
        var targetReporter =
            issue.MemberName != null &&
            containerSymbol.TryGetMember(issue.MemberName, out var memberSym)
                ? (IBetterSymbol) memberSym
                : containerSymbol;
        targetReporter.ReportDiagnosticModel(
            DiagnosticModel.Create(
                FIXED_SIZE_SMALLER_THAN_MEMBERS_RULE.DiagnosticDescriptor,
                targetReporter.Symbol.Locations.FirstOrDefault(),
                targetReporter.Name,
                issue.TargetBytes.ToString(),
                issue.RequiredMinBytes.ToString()));
      }
    }

    _ = minSize;
  }
}
