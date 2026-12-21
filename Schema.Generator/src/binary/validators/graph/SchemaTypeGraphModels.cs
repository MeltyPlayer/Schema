using System;
using System.Collections.Generic;
using System.Linq;

using schema.util.diagnostics;
using schema.util.generators;


namespace schema.binary.validators;

public readonly record struct SchemaChildRef(
    string TargetTypeKey,
    bool IsUnionCaseExplicit,
    int MemberOrdinal = 0,
    bool IsMultipleOrNullable = false);

public readonly record struct MemberProvideEntry(
    int MemberOrdinal,
    EquatableArray<string> ExportedKeys);

public readonly record struct RequiredInjectEntry(
    string RequiredTypeKey,
    string MemberName,
    string DisplayTypeName,
    bool AllowSelfProvide = false,
    int MemberOrdinal = 0);

public readonly record struct QueueSectionEntry(
    SchemaKeyModel QueueKey,
    int MemberOrdinal);

public readonly record struct ScopeTrackingNodeSummary(
    string TypeKey,
    EquatableArray<string> DomainBaseAndInterfaceKeys,
    EquatableArray<string> ScopeTrackedTypeKeys);

public enum RwRoleKind {
  R_SEQUENCE_LENGTH,
  R_INNER_SEQUENCE_LENGTH,
  W_LENGTH_OF_SEQUENCE,
  R_BYTE_LENGTH,
  R_INNER_BYTE_LENGTH,
  W_BYTE_LENGTH_OF,
  R_STRING_LENGTH,
  W_LENGTH_OF_STRING,
  R_STRING_BYTE_LENGTH,
  W_STRING_BYTE_COUNT_OF,
  R_AT_POSITION,
  W_POINTER_TO,
  R_AT_POSITION_OR_NULL,
  W_POINTER_TO_OR_NULL,
  R_SCOPED_SIZE,
  W_SIZE_OF_MEMBER,
  R_POINTERS_TO_ELEMENTS,
  R_POINTERS_TO_ELEMENTS_OR_NULL,
  R_IF,
  W_HAS_VALUE,
}

public sealed class RwRoleEntry : IEquatable<RwRoleEntry> {
  public required string MemberName { get; init; }
  public required RwRoleKind Role { get; init; }
  public required string AttributeDisplayName { get; init; }
  public required bool IsTargetResolved { get; init; }
  public required bool IsViaInject { get; init; }
  public required bool IsTargetReadOnlyOrIgnored { get; init; }
  public required string TargetTypeKey { get; init; }
  public required string TargetMemberName { get; init; }
  public LocationModel Location { get; init; } = LocationModel.None;

  public bool Equals(RwRoleEntry? other) {
    if (ReferenceEquals(this, other)) {
      return true;
    }

    if (other is null) {
      return false;
    }

    return this.MemberName == other.MemberName &&
           this.Role == other.Role &&
           this.AttributeDisplayName == other.AttributeDisplayName &&
           this.IsTargetResolved == other.IsTargetResolved &&
           this.IsViaInject == other.IsViaInject &&
           this.IsTargetReadOnlyOrIgnored == other.IsTargetReadOnlyOrIgnored &&
           this.TargetTypeKey == other.TargetTypeKey &&
           this.TargetMemberName == other.TargetMemberName;
  }

  public override bool Equals(object? obj) => this.Equals(obj as RwRoleEntry);

  public override int GetHashCode() {
    unchecked {
      var hash = 17;
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.MemberName);
      hash = hash * 31 + (int) this.Role;
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.AttributeDisplayName);
      hash = hash * 31 + this.IsTargetResolved.GetHashCode();
      hash = hash * 31 + this.IsViaInject.GetHashCode();
      hash = hash * 31 + this.IsTargetReadOnlyOrIgnored.GetHashCode();
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.TargetTypeKey);
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.TargetMemberName);
      return hash;
    }
  }
}

public readonly struct SizeOfBasePositionScopeEntry(
    string memberName,
    LocationModel location) : IEquatable<SizeOfBasePositionScopeEntry> {
  public string MemberName { get; } = memberName;
  public LocationModel Location { get; } = location;

  // Intentionally excludes Location so unrelated line shifts don't invalidate caches.
  public bool Equals(SizeOfBasePositionScopeEntry other)
    => this.MemberName == other.MemberName;

  public override bool Equals(object? obj)
    => obj is SizeOfBasePositionScopeEntry other && this.Equals(other);

  public override int GetHashCode()
    => StringComparer.Ordinal.GetHashCode(this.MemberName ?? "");
}

public readonly record struct SchemaGraphDiagnostic(
    string TargetTypeKey,
    bool TargetHasBinarySchema,
    DiagnosticModel Diagnostic);

public sealed class SchemaTypeGraphNode : IEquatable<SchemaTypeGraphNode> {
  public required string TypeKey { get; init; }
  public required string DisplayName { get; init; }
  public LocationModel Location { get; init; } = LocationModel.None;
  public bool IsGenericDefinition { get; init; }
  public bool IsAbstractOrInterface { get; init; }
  public bool HasBinarySchemaAttribute { get; init; }
  public bool IsSerializable { get; init; }
  public bool NeedsRead { get; init; }
  public bool NeedsWrite { get; init; }
  public bool HasPositionOriginBoundary { get; init; }
  public bool HasOpenBinarySerializableMember { get; init; }
  public EquatableArray<SchemaKeyModel> EmitQueues { get; init; }
  public EquatableArray<SchemaKeyModel> UsedQueues { get; init; }
  public EquatableArray<QueueSectionEntry> EmitQueueEntries { get; init; }
  public EquatableArray<QueueSectionEntry> UsedQueueEntries { get; init; }
  public EquatableArray<string> ContainerProvidedKeys { get; init; }
  public EquatableArray<MemberProvideEntry> MemberProvides { get; init; }
  public EquatableArray<RequiredInjectEntry> RequiredInjects { get; init; }
  public EquatableArray<SchemaChildRef> DirectChildren { get; init; }
  public EquatableArray<string> DomainBaseAndInterfaceKeys { get; init; }
  public EquatableArray<RwRoleEntry> RwEntries { get; init; }
  public EquatableArray<string> DeferredMembers { get; init; }
  public EquatableArray<string> ScopeTrackedTypeKeys { get; init; }
  public EquatableArray<SizeOfBasePositionScopeEntry> SizeOfBasePositionScopeEntries { get; init; }

  public bool TryGetEmitOrdinal(SchemaKeyModel queueKey, out int emitOrdinal) {
    var canonicalKey = queueKey.CanonicalKey;
    foreach (var entry in this.EmitQueueEntries) {
      if (entry.QueueKey.CanonicalKey == canonicalKey) {
        emitOrdinal = entry.MemberOrdinal;
        return true;
      }
    }

    foreach (var emitQueue in this.EmitQueues) {
      if (emitQueue.CanonicalKey == canonicalKey) {
        emitOrdinal = int.MaxValue;
        return true;
      }
    }

    emitOrdinal = -1;
    return false;
  }

  public bool ContainsUsedQueue(SchemaKeyModel queueKey) {
    var canonicalKey = queueKey.CanonicalKey;
    foreach (var usedQueue in this.UsedQueues) {
      if (usedQueue.CanonicalKey == canonicalKey) {
        return true;
      }
    }
    return false;
  }

  public bool ContainsEmitQueue(SchemaKeyModel queueKey) {
    var canonicalKey = queueKey.CanonicalKey;
    foreach (var emitQueue in this.EmitQueues) {
      if (emitQueue.CanonicalKey == canonicalKey) {
        return true;
      }
    }
    return false;
  }

  public int GetMaxUsedOrdinal(SchemaKeyModel queueKey) {
    var canonicalKey = queueKey.CanonicalKey;
    var maxOrd = -1;
    foreach (var entry in this.UsedQueueEntries) {
      if (entry.QueueKey.CanonicalKey == canonicalKey &&
          entry.MemberOrdinal > maxOrd) {
        maxOrd = entry.MemberOrdinal;
      }
    }

    return maxOrd;
  }

  public int GetMinUsedOrdinal(SchemaKeyModel queueKey) {
    var canonicalKey = queueKey.CanonicalKey;
    var minOrd = int.MaxValue;
    foreach (var entry in this.UsedQueueEntries) {
      if (entry.QueueKey.CanonicalKey == canonicalKey &&
          entry.MemberOrdinal < minOrd) {
        minOrd = entry.MemberOrdinal;
      }
    }

    return minOrd;
  }

  public bool Equals(SchemaTypeGraphNode? other) {
    if (ReferenceEquals(this, other)) {
      return true;
    }

    if (other is null) {
      return false;
    }

    // Intentionally excludes Location so unrelated line shifts don't invalidate caches.
    return this.TypeKey == other.TypeKey &&
           this.DisplayName == other.DisplayName &&
           this.IsGenericDefinition == other.IsGenericDefinition &&
           this.IsAbstractOrInterface == other.IsAbstractOrInterface &&
           this.HasBinarySchemaAttribute == other.HasBinarySchemaAttribute &&
           this.IsSerializable == other.IsSerializable &&
           this.NeedsRead == other.NeedsRead &&
           this.NeedsWrite == other.NeedsWrite &&
           this.HasPositionOriginBoundary == other.HasPositionOriginBoundary &&
           this.HasOpenBinarySerializableMember == other.HasOpenBinarySerializableMember &&
           this.EmitQueues.Equals(other.EmitQueues) &&
           this.UsedQueues.Equals(other.UsedQueues) &&
           this.EmitQueueEntries.Equals(other.EmitQueueEntries) &&
           this.UsedQueueEntries.Equals(other.UsedQueueEntries) &&
           this.ContainerProvidedKeys.Equals(other.ContainerProvidedKeys) &&
           this.MemberProvides.Equals(other.MemberProvides) &&
           this.RequiredInjects.Equals(other.RequiredInjects) &&
           this.DirectChildren.Equals(other.DirectChildren) &&
           this.DomainBaseAndInterfaceKeys.Equals(other.DomainBaseAndInterfaceKeys) &&
           this.RwEntries.Equals(other.RwEntries) &&
           this.DeferredMembers.Equals(other.DeferredMembers) &&
           this.ScopeTrackedTypeKeys.Equals(other.ScopeTrackedTypeKeys) &&
           this.SizeOfBasePositionScopeEntries.Equals(other.SizeOfBasePositionScopeEntries);
  }

  public override bool Equals(object? obj) => this.Equals(obj as SchemaTypeGraphNode);

  public override int GetHashCode() {
    unchecked {
      var hash = 17;
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.TypeKey);
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.DisplayName);
      hash = hash * 31 + this.IsGenericDefinition.GetHashCode();
      hash = hash * 31 + this.IsAbstractOrInterface.GetHashCode();
      hash = hash * 31 + this.HasBinarySchemaAttribute.GetHashCode();
      hash = hash * 31 + this.IsSerializable.GetHashCode();
      hash = hash * 31 + this.NeedsRead.GetHashCode();
      hash = hash * 31 + this.NeedsWrite.GetHashCode();
      hash = hash * 31 + this.HasPositionOriginBoundary.GetHashCode();
      hash = hash * 31 + this.HasOpenBinarySerializableMember.GetHashCode();
      hash = hash * 31 + this.EmitQueues.GetHashCode();
      hash = hash * 31 + this.UsedQueues.GetHashCode();
      hash = hash * 31 + this.EmitQueueEntries.GetHashCode();
      hash = hash * 31 + this.UsedQueueEntries.GetHashCode();
      hash = hash * 31 + this.ContainerProvidedKeys.GetHashCode();
      hash = hash * 31 + this.MemberProvides.GetHashCode();
      hash = hash * 31 + this.RequiredInjects.GetHashCode();
      hash = hash * 31 + this.DirectChildren.GetHashCode();
      hash = hash * 31 + this.DomainBaseAndInterfaceKeys.GetHashCode();
      hash = hash * 31 + this.RwEntries.GetHashCode();
      hash = hash * 31 + this.DeferredMembers.GetHashCode();
      hash = hash * 31 + this.ScopeTrackedTypeKeys.GetHashCode();
      hash = hash * 31 + this.SizeOfBasePositionScopeEntries.GetHashCode();
      return hash;
    }
  }
}
