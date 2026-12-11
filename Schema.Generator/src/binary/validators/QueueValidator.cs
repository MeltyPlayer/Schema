using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class QueueValidator
    : IContainerValidator, IValueMemberValidator {
  public static readonly Rule QUEUE_NAME_MUST_NOT_BE_EMPTY_RULE
      = new(
          $"{nameof(WDeferWithinAttribute)} name must not be empty",
          $"Member or container '{{0}}' has a queue attribute with an empty name.");

  public static readonly Rule DUPLICATE_EMIT_QUEUE_RULE
      = new(
          $"Duplicate {nameof(WEmitDeferredAtEndAttribute)}",
          $"Container declares duplicate {nameof(WEmitDeferredAtEndAttribute)} or {nameof(WEmitDeferredAtAttribute)} entries for the same queue.");

  public static readonly Rule EMIT_QUEUE_NOT_USED_RULE
      = new(
          $"{nameof(WEmitDeferredAtEndAttribute)} references an unused queue",
          $"Container '{{0}}' has {nameof(WEmitDeferredAtEndAttribute)}(\"{{1}}\"), which is not used by it or any reachable child within its position scope.");

  public static readonly Rule MISSING_EMIT_QUEUE_RULE
      = new(
          $"Missing {nameof(WEmitDeferredAtEndAttribute)} for queue",
          $"Container '{{0}}' can reach queue '{{1}}' (from '{{2}}') without an enclosing {nameof(WEmitDeferredAtEndAttribute)}.");

  public static readonly Rule EMIT_AT_INVALID_MEMBER_RULE
      = new(
          $"{nameof(WEmitDeferredAtAttribute)} cannot be placed on skipped or non-write member",
          $"Member '{{0}}' cannot use {nameof(WEmitDeferredAtAttribute)} because it is ignored, injected, or not a serialized/write member.");

  public static readonly Rule DEFERRED_AFTER_EMIT_RULE
      = new(
          "Member defers to queue after [WEmitDeferredAt]",
          "Member '{0}' uses queue '{1}' at or after [WEmitDeferredAt(\"{1}\")] in '{2}'. Place [WEmitDeferredAt] after all members targeting that queue.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var seenEmitQueues = new Dictionary<string, int>(StringComparer.Ordinal);
    var members = containerSymbol.TypedSymbol.GetInstanceMembers().ToArray();
    var memberOrdinal = 0;

    foreach (var member in members) {
      if (member is not (IFieldSymbol or IPropertySymbol or IMethodSymbol) ||
          member is IPropertySymbol { IsIndexer: true }) {
        continue;
      }

      var currentOrdinal = memberOrdinal++;
      var memberBetter = containerSymbol.GetMember(member);
      var emitAtAttrs = memberBetter.GetAttributes<WEmitDeferredAtAttribute>().ToArray();
      if (emitAtAttrs.Length == 0) {
        continue;
      }

      var isIgnoredOrInjected =
          memberBetter.HasAttribute<IgnoreAttribute>() ||
          memberBetter.HasAttribute<InjectIntoContextAttribute>();
      var isNonWriteMethod =
          member is IMethodSymbol && !memberBetter.HasAttribute<WLogicAttribute>();
      if (isIgnoredOrInjected || isNonWriteMethod) {
        memberBetter.Report(EMIT_AT_INVALID_MEMBER_RULE);
      }

      foreach (var emitAtAttr in emitAtAttrs) {
        if (string.IsNullOrWhiteSpace(emitAtAttr.Name)) {
          memberBetter.Report(QUEUE_NAME_MUST_NOT_BE_EMPTY_RULE);
          continue;
        }

        if (seenEmitQueues.ContainsKey(emitAtAttr.Name)) {
          memberBetter.Report(DUPLICATE_EMIT_QUEUE_RULE);
        } else {
          seenEmitQueues[emitAtAttr.Name] = currentOrdinal;
        }
      }
    }

    var emitAttrs = containerSymbol.GetAttributes<WEmitDeferredAtEndAttribute>()
                                   .ToArray();
    foreach (var emitAttr in emitAttrs) {
      if (string.IsNullOrWhiteSpace(emitAttr.Name)) {
        containerSymbol.Report(QUEUE_NAME_MUST_NOT_BE_EMPTY_RULE);
        continue;
      }

      if (seenEmitQueues.ContainsKey(emitAttr.Name)) {
        containerSymbol.Report(DUPLICATE_EMIT_QUEUE_RULE);
      } else {
        seenEmitQueues[emitAttr.Name] = int.MaxValue;
      }
    }

    // Verify no member directly targets a queue on or after that queue's [WEmitDeferredAt] anchor.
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
          memberBetter.HasAttribute<InjectIntoContextAttribute>()) {
        continue;
      }

      void CheckUsedQueue(string? qName) {
        if (!string.IsNullOrWhiteSpace(qName) &&
            seenEmitQueues.TryGetValue(qName!, out var emitOrd) &&
            currentOrdinal >= emitOrd) {
          memberBetter.ReportDiagnosticModel(DiagnosticModel.Create(
              DEFERRED_AFTER_EMIT_RULE.DiagnosticDescriptor,
              member.Locations.FirstOrDefault(),
              member.Name,
              qName!,
              containerSymbol.Name));
        }
      }

      if (memberBetter.TryGetAttribute<WDeferWithinAttribute>(out var deferAttr)) {
        CheckUsedQueue(deferAttr.Name);
      }

      if (memberBetter.GetAttribute<WPointerToAttribute>() is { } p1) {
        CheckUsedQueue(p1.BaseQueue);
      }
      if (memberBetter.GetAttribute<WPointerToOrNullAttribute>() is { } p2) {
        CheckUsedQueue(p2.BaseQueue);
      }
      if (memberBetter.GetAttribute<PointersToElementsAttribute>() is { } p3) {
        CheckUsedQueue(p3.BaseQueue);
      }
      if (memberBetter.GetAttribute<PointersToElementsOrNullAttribute>() is { } p4) {
        CheckUsedQueue(p4.BaseQueue);
      }
    }
  }

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    if (!memberSymbol.TryGetAttribute<WDeferWithinAttribute>(out var queueAttr)) {
      return;
    }

    if (string.IsNullOrWhiteSpace(queueAttr.Name)) {
      memberSymbol.Report(QUEUE_NAME_MUST_NOT_BE_EMPTY_RULE);
    }
  }
}
