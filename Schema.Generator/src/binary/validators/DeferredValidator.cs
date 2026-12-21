using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class DeferredValidator
    : IContainerValidator, IValueMemberValidator {
  public static readonly Rule DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE
      = new(
          $"{nameof(WDeferToAttribute)} name must not be empty",
          $"Member or container '{{0}}' has a deferred attribute with an empty name.");

  public static readonly Rule DUPLICATE_EMIT_DEFERRED_RULE
      = new(
          $"Duplicate {nameof(WEmitDeferredAtEndAttribute)}",
          $"Container declares duplicate {nameof(WEmitDeferredAtEndAttribute)} or {nameof(WEmitDeferredAtAttribute)} entries for the same deferred block.");

  public static readonly Rule EMIT_DEFERRED_NOT_USED_RULE
      = new(
          $"{nameof(WEmitDeferredAtEndAttribute)} references an unused deferred block",
          $"Container '{{0}}' has {nameof(WEmitDeferredAtEndAttribute)}(\"{{1}}\"), which is not used by it or any reachable child within its position scope.");

  public static readonly Rule MISSING_EMIT_DEFERRED_RULE
      = new(
          $"Missing {nameof(WEmitDeferredAtEndAttribute)} for deferred block",
          $"Container '{{0}}' can reach deferred block '{{1}}' (from '{{2}}') without an enclosing {nameof(WEmitDeferredAtEndAttribute)}.");

  public static readonly Rule EMIT_AT_INVALID_MEMBER_RULE
      = new(
          $"{nameof(WEmitDeferredAtAttribute)} cannot be placed on skipped or non-write member",
          $"Member '{{0}}' cannot use {nameof(WEmitDeferredAtAttribute)} because it is ignored, injected, or not a serialized/write member.");

  public static readonly Rule DEFERRED_AFTER_EMIT_RULE
      = new(
          "Member defers to deferred block after [WEmitDeferredAt]",
          "Member '{0}' defers to '{1}' at or after [WEmitDeferredAt(\"{1}\")] in '{2}'. Place [WEmitDeferredAt] after all members targeting that deferred block.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var seenEmitDeferred = new Dictionary<string, int>(StringComparer.Ordinal);
    var members = containerSymbol.TypedSymbol.GetInstanceMembers().ToArray();
    var memberOrdinal = 0;

    foreach (var member in members) {
      if (member is not (IFieldSymbol or IPropertySymbol or IMethodSymbol) ||
          member is IPropertySymbol { IsIndexer: true }) {
        continue;
      }

      var currentOrdinal = memberOrdinal++;
      var memberBetter = containerSymbol.GetMember(member);
      var emitAtAttrs = member.GetAttributeData<WEmitDeferredAtAttribute>().ToArray();
      if (emitAtAttrs.Length == 0) {
        continue;
      }

      var isIgnoredOrInjected =
          memberBetter.HasAttribute<IgnoreAttribute>() ||
          member.HasAttribute<InjectFromContextAttribute>();
      var isNonWriteMethod =
          member is IMethodSymbol && !memberBetter.HasAttribute<WLogicAttribute>();
      if (isIgnoredOrInjected || isNonWriteMethod) {
        memberBetter.Report(EMIT_AT_INVALID_MEMBER_RULE);
      }

      foreach (var emitAtAttr in emitAtAttrs) {
        if (!SchemaKeyParser.TryParseDeferredAttribute(emitAtAttr, out var deferredKey)) {
          memberBetter.Report(DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE);
          continue;
        }

        if (seenEmitDeferred.ContainsKey(deferredKey.CanonicalKey)) {
          memberBetter.Report(DUPLICATE_EMIT_DEFERRED_RULE);
        } else {
          seenEmitDeferred[deferredKey.CanonicalKey] = currentOrdinal;
        }
      }
    }

    var emitAttrs = containerSymbol.TypedSymbol.GetAttributeData<WEmitDeferredAtEndAttribute>()
                                   .ToArray();
    foreach (var emitAttr in emitAttrs) {
      if (!SchemaKeyParser.TryParseDeferredAttribute(emitAttr, out var deferredKey)) {
        containerSymbol.Report(DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE);
        continue;
      }

      if (seenEmitDeferred.ContainsKey(deferredKey.CanonicalKey)) {
        containerSymbol.Report(DUPLICATE_EMIT_DEFERRED_RULE);
      } else {
        seenEmitDeferred[deferredKey.CanonicalKey] = int.MaxValue;
      }
    }

    // Verify no member directly defers to a block on or after that block's [WEmitDeferredAt] anchor.
    memberOrdinal = 0;
    foreach (var member in members) {
      if (member is not (IFieldSymbol or IPropertySymbol or IMethodSymbol) ||
          member is IPropertySymbol { IsIndexer: true }) {
        continue;
      }

      var currentOrdinal = memberOrdinal++;
      if (member is IMethodSymbol) {
        continue;
      }

      var memberBetter = containerSymbol.GetMember(member);
      if (memberBetter.HasAttribute<IgnoreAttribute>() ||
          member.HasAttribute<InjectFromContextAttribute>()) {
        continue;
      }

      foreach (var attrData in member.GetAttributes()) {
        if (SchemaAttributeCatalog.TryGetDeferredReference(
                attrData,
                out var dKey,
                out var isDeferTarget) &&
            isDeferTarget &&
            !dKey.IsEmpty &&
            seenEmitDeferred.TryGetValue(dKey.CanonicalKey, out var emitOrd) &&
            currentOrdinal >= emitOrd) {
          memberBetter.ReportDiagnosticModel(DiagnosticModel.Create(
              DEFERRED_AFTER_EMIT_RULE.DiagnosticDescriptor,
              member.Locations.FirstOrDefault(),
              member.Name,
              dKey.FormatForValidatorArg(),
              containerSymbol.Name));
        }
      }
    }
  }

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    foreach (var attrData in memberSymbol.Symbol.GetAttributeData<WDeferToAttribute>()) {
      if (!SchemaKeyParser.TryParseDeferredAttribute(attrData, out _)) {
        memberSymbol.Report(DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE);
        return;
      }
    }

    if (boundAttributes.GetKeyedPointer() is {
            TargetKind: KeyedPointerTargetKind.DEFERRED,
            HasInvalidTargetKey: true
        }) {
      memberSymbol.Report(DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE);
    }
  }
}

