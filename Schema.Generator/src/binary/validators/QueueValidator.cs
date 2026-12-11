using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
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
          $"Container declares duplicate {nameof(WEmitDeferredAtEndAttribute)} entries for the same queue.");

  public static readonly Rule EMIT_QUEUE_NOT_USED_RULE
      = new(
          $"{nameof(WEmitDeferredAtEndAttribute)} references an unused queue",
          $"Container '{{0}}' has {nameof(WEmitDeferredAtEndAttribute)}(\"{{1}}\"), which is not used by it or any reachable child within its position scope.");

  public static readonly Rule MISSING_EMIT_QUEUE_RULE
      = new(
          $"Missing {nameof(WEmitDeferredAtEndAttribute)} for queue",
          $"Container '{{0}}' can reach queue '{{1}}' (from '{{2}}') without an enclosing {nameof(WEmitDeferredAtEndAttribute)}.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var emitAttrs = containerSymbol.GetAttributes<WEmitDeferredAtEndAttribute>()
                                   .ToArray();

    var seenEmitQueues = new HashSet<string>(StringComparer.Ordinal);
    foreach (var emitAttr in emitAttrs) {
      if (string.IsNullOrWhiteSpace(emitAttr.Name)) {
        containerSymbol.Report(QUEUE_NAME_MUST_NOT_BE_EMPTY_RULE);
        continue;
      }

      if (!seenEmitQueues.Add(emitAttr.Name)) {
        containerSymbol.Report(DUPLICATE_EMIT_QUEUE_RULE);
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
