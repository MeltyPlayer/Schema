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

public readonly record struct DeferredSectionEntry(
    SchemaKeyModel DeferredKey,
    int MemberOrdinal,
    bool RequiresEmitAfter = true);

public readonly struct MarkedLabelEntry(
    SchemaKeyModel labelKey,
    string memberName,
    bool isConditional,
    int memberOrdinal,
    LocationModel location) : IEquatable<MarkedLabelEntry> {
  public SchemaKeyModel LabelKey { get; } = labelKey;
  public string MemberName { get; } = memberName;
  public bool IsConditional { get; } = isConditional;
  public int MemberOrdinal { get; } = memberOrdinal;
  public LocationModel Location { get; } = location;

  public bool Equals(MarkedLabelEntry other)
    => this.LabelKey.Equals(other.LabelKey) &&
       this.MemberName == other.MemberName &&
       this.IsConditional == other.IsConditional &&
       this.MemberOrdinal == other.MemberOrdinal &&
       this.Location.Equals(other.Location);

  public override bool Equals(object? obj)
    => obj is MarkedLabelEntry other && this.Equals(other);

  public override int GetHashCode() {
    unchecked {
      var hash = 17;
      hash = hash * 31 + this.LabelKey.GetHashCode();
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.MemberName ?? "");
      hash = hash * 31 + this.IsConditional.GetHashCode();
      hash = hash * 31 + this.MemberOrdinal;
      hash = hash * 31 + this.Location.GetHashCode();
      return hash;
    }
  }
}

public readonly struct LabelPointerEntry(
    SchemaKeyModel labelKey,
    string memberName,
    bool isNullable,
    bool isBaseLabel,
    int memberOrdinal,
    LocationModel location) : IEquatable<LabelPointerEntry> {
  public SchemaKeyModel LabelKey { get; } = labelKey;
  public string MemberName { get; } = memberName;
  public bool IsNullable { get; } = isNullable;
  public bool IsBaseLabel { get; } = isBaseLabel;
  public int MemberOrdinal { get; } = memberOrdinal;
  public LocationModel Location { get; } = location;

  public bool Equals(LabelPointerEntry other)
    => this.LabelKey.Equals(other.LabelKey) &&
       this.MemberName == other.MemberName &&
       this.IsNullable == other.IsNullable &&
       this.IsBaseLabel == other.IsBaseLabel &&
       this.MemberOrdinal == other.MemberOrdinal &&
       this.Location.Equals(other.Location);

  public override bool Equals(object? obj)
    => obj is LabelPointerEntry other && this.Equals(other);

  public override int GetHashCode() {
    unchecked {
      var hash = 17;
      hash = hash * 31 + this.LabelKey.GetHashCode();
      hash = hash * 31 + StringComparer.Ordinal.GetHashCode(this.MemberName ?? "");
      hash = hash * 31 + this.IsNullable.GetHashCode();
      hash = hash * 31 + this.IsBaseLabel.GetHashCode();
      hash = hash * 31 + this.MemberOrdinal;
      hash = hash * 31 + this.Location.GetHashCode();
      return hash;
    }
  }
}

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
  W_POINTER_TO_LABEL,
  W_POINTER_TO_LABEL_OR_NULL,
  W_POINTER_TO_DEFERRED,
  W_POINTER_TO_DEFERRED_OR_NULL,
  R_SCOPED_SIZE,
  W_SIZE_OF_MEMBER,
  R_POINTERS_TO_ELEMENTS,
  R_POINTERS_TO_ELEMENTS_OR_NULL,
  R_IF,
  R_IF_NOT,
  R_IF_FLAG,
  R_IF_NOT_FLAG,
  W_HAS_VALUE,
  W_IS_NULL,
  W_HAS_VALUE_FLAG,
  W_IS_NULL_FLAG,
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
           this.TargetMemberName == other.TargetMemberName &&
           this.Location.Equals(other.Location);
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
      hash = hash * 31 + this.Location.GetHashCode();
      return hash;
    }
  }
}

public readonly struct SizeOfBasePositionScopeEntry(
    string memberName,
    LocationModel location) : IEquatable<SizeOfBasePositionScopeEntry> {
  public string MemberName { get; } = memberName;
  public LocationModel Location { get; } = location;

  public bool Equals(SizeOfBasePositionScopeEntry other)
    => this.MemberName == other.MemberName &&
       this.Location.Equals(other.Location);

  public override bool Equals(object? obj)
    => obj is SizeOfBasePositionScopeEntry other && this.Equals(other);

  public override int GetHashCode() {
    unchecked {
      return (StringComparer.Ordinal.GetHashCode(this.MemberName ?? "") * 31) +
             this.Location.GetHashCode();
    }
  }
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
  public EquatableArray<SchemaKeyModel> EmitDeferred { get; init; }
  public EquatableArray<SchemaKeyModel> UsedDeferred { get; init; }
  public EquatableArray<DeferredSectionEntry> EmitDeferredEntries { get; init; }
  public EquatableArray<DeferredSectionEntry> UsedDeferredEntries { get; init; }
  public EquatableArray<MarkedLabelEntry> MarkedLabels { get; init; }
  public EquatableArray<LabelPointerEntry> LabelPointers { get; init; }
  public EquatableArray<string> ContainerProvidedKeys { get; init; }
  public EquatableArray<MemberProvideEntry> MemberProvides { get; init; }
  public EquatableArray<RequiredInjectEntry> RequiredInjects { get; init; }
  public EquatableArray<SchemaChildRef> DirectChildren { get; init; }
  public EquatableArray<string> DomainBaseAndInterfaceKeys { get; init; }
  public EquatableArray<RwRoleEntry> RwEntries { get; init; }
  public EquatableArray<string> DeferredMembers { get; init; }
  public EquatableArray<string> ScopeTrackedTypeKeys { get; init; }
  public EquatableArray<SizeOfBasePositionScopeEntry> SizeOfBasePositionScopeEntries { get; init; }

  public bool HasAnyDeferral {
    get {
      foreach (var entry in this.UsedDeferredEntries) {
        if (entry.RequiresEmitAfter) {
          return true;
        }
      }
      return false;
    }
  }

  public bool TryGetEmitOrdinal(SchemaKeyModel deferredKey, out int emitOrdinal) {
    var canonicalKey = deferredKey.CanonicalKey;
    foreach (var entry in this.EmitDeferredEntries) {
      if (entry.DeferredKey.CanonicalKey == canonicalKey) {
        emitOrdinal = entry.MemberOrdinal;
        return true;
      }
    }

    foreach (var emitDef in this.EmitDeferred) {
      if (emitDef.CanonicalKey == canonicalKey) {
        emitOrdinal = int.MaxValue;
        return true;
      }
    }

    emitOrdinal = -1;
    return false;
  }

  public bool ContainsUsedDeferred(SchemaKeyModel deferredKey) {
    var canonicalKey = deferredKey.CanonicalKey;
    foreach (var usedDef in this.UsedDeferred) {
      if (usedDef.CanonicalKey == canonicalKey) {
        return true;
      }
    }
    return false;
  }

  public bool ContainsEmitDeferred(SchemaKeyModel deferredKey) {
    var canonicalKey = deferredKey.CanonicalKey;
    foreach (var emitDef in this.EmitDeferred) {
      if (emitDef.CanonicalKey == canonicalKey) {
        return true;
      }
    }
    return false;
  }

  public bool HasDeferralFor(SchemaKeyModel deferredKey) {
    var canonicalKey = deferredKey.CanonicalKey;
    foreach (var entry in this.UsedDeferredEntries) {
      if (entry.DeferredKey.CanonicalKey == canonicalKey &&
          entry.RequiresEmitAfter) {
        return true;
      }
    }
    return false;
  }

  public bool ContainsNonDeferralReference(SchemaKeyModel deferredKey) {
    var canonicalKey = deferredKey.CanonicalKey;
    foreach (var entry in this.UsedDeferredEntries) {
      if (entry.DeferredKey.CanonicalKey == canonicalKey &&
          !entry.RequiresEmitAfter) {
        return true;
      }
    }
    return false;
  }

  public int GetMaxDeferOrdinal(SchemaKeyModel deferredKey) {
    var canonicalKey = deferredKey.CanonicalKey;
    var maxOrd = -1;
    foreach (var entry in this.UsedDeferredEntries) {
      if (entry.DeferredKey.CanonicalKey == canonicalKey &&
          entry.RequiresEmitAfter &&
          entry.MemberOrdinal > maxOrd) {
        maxOrd = entry.MemberOrdinal;
      }
    }

    return maxOrd;
  }

  public int GetMinDeferOrdinal(SchemaKeyModel deferredKey) {
    var canonicalKey = deferredKey.CanonicalKey;
    var minOrd = int.MaxValue;
    foreach (var entry in this.UsedDeferredEntries) {
      if (entry.DeferredKey.CanonicalKey == canonicalKey &&
          entry.RequiresEmitAfter &&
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

    return this.TypeKey == other.TypeKey &&
           this.DisplayName == other.DisplayName &&
           this.Location.Equals(other.Location) &&
           this.IsGenericDefinition == other.IsGenericDefinition &&
           this.IsAbstractOrInterface == other.IsAbstractOrInterface &&
           this.HasBinarySchemaAttribute == other.HasBinarySchemaAttribute &&
           this.IsSerializable == other.IsSerializable &&
           this.NeedsRead == other.NeedsRead &&
           this.NeedsWrite == other.NeedsWrite &&
           this.HasPositionOriginBoundary == other.HasPositionOriginBoundary &&
           this.HasOpenBinarySerializableMember == other.HasOpenBinarySerializableMember &&
           this.EmitDeferred.Equals(other.EmitDeferred) &&
           this.UsedDeferred.Equals(other.UsedDeferred) &&
           this.EmitDeferredEntries.Equals(other.EmitDeferredEntries) &&
           this.UsedDeferredEntries.Equals(other.UsedDeferredEntries) &&
           this.MarkedLabels.Equals(other.MarkedLabels) &&
           this.LabelPointers.Equals(other.LabelPointers) &&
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
      hash = hash * 31 + this.Location.GetHashCode();
      hash = hash * 31 + this.IsGenericDefinition.GetHashCode();
      hash = hash * 31 + this.IsAbstractOrInterface.GetHashCode();
      hash = hash * 31 + this.HasBinarySchemaAttribute.GetHashCode();
      hash = hash * 31 + this.IsSerializable.GetHashCode();
      hash = hash * 31 + this.NeedsRead.GetHashCode();
      hash = hash * 31 + this.NeedsWrite.GetHashCode();
      hash = hash * 31 + this.HasPositionOriginBoundary.GetHashCode();
      hash = hash * 31 + this.HasOpenBinarySerializableMember.GetHashCode();
      hash = hash * 31 + this.EmitDeferred.GetHashCode();
      hash = hash * 31 + this.UsedDeferred.GetHashCode();
      hash = hash * 31 + this.EmitDeferredEntries.GetHashCode();
      hash = hash * 31 + this.UsedDeferredEntries.GetHashCode();
      hash = hash * 31 + this.MarkedLabels.GetHashCode();
      hash = hash * 31 + this.LabelPointers.GetHashCode();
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
