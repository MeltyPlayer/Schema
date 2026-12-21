using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.symbols;

namespace schema.binary.parser;

internal static class SwitchTagParser {
  public readonly record struct ResolvedSwitchTag(
      string Name,
      ITypeSymbol TypeSymbol,
      string QualifiedTypeName,
      bool IsNullable,
      bool HasPropertyOrField,
      bool IsWritableMember,
      bool IsInitOnly,
      bool CanAssignInReadNew,
      bool HasMultipleSwitchTags,
      bool HasConflictingBinaryAttributes,
      bool HasReadOnlyError,
      ISymbol? DiagnosticSymbol);

  public static bool TryFindSwitchTag(
      INamedTypeSymbol targetSymbol,
      INamedTypeSymbol qualifiedRelativeTo,
      ReadNewParser.PreAnalysis? preReadNew,
      out ResolvedSwitchTag? resolved) {
    resolved = null;

    var entries = new List<(string Name,
                            ISymbol Symbol,
                            ITypeSymbol TypeSymbol,
                            bool HasPropertyOrField,
                            bool IsWritableMember,
                            bool IsInitOnly,
                            bool HasConflictingBinaryAttrs)>();
    var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    for (var cur = targetSymbol;
         cur != null && cur.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType);
         cur = cur.BaseType) {
      foreach (var member in cur.GetMembers()) {
        if (member.IsStatic || member is not (IFieldSymbol or IPropertySymbol)) {
          continue;
        }
        if (member is IFieldSymbol fieldSym && fieldSym.AssociatedSymbol != null) {
          continue;
        }

        if (!member.HasAttribute<SwitchTagAttribute>()) {
          continue;
        }

        var (memberType, isWritable, isInitOnly) = member switch {
            IFieldSymbol f => (f.Type, !f.IsReadOnly, false),
            IPropertySymbol p => (p.Type, p.SetMethod != null, p.SetMethod?.IsInitOnly == true),
            _ => (null!, false, false),
        };

        var hasConflictingBinaryAttrs = member.GetAttributes().Any(
            a => a.AttributeClass is { } cls &&
                 !cls.IsType<SwitchTagAttribute>() &&
                 SchemaAttributeCatalog.IsSchemaAttribute(cls));

        seenNames.Add(member.Name);
        entries.Add((
            member.Name,
            member,
            memberType,
            HasPropertyOrField: true,
            IsWritableMember: isWritable,
            IsInitOnly: isInitOnly,
            HasConflictingBinaryAttrs: hasConflictingBinaryAttrs));
      }
    }

    // Also inspect instance constructors for [SwitchTag] parameters (e.g. primary ctors or custom ctors).
    var matchingMemberLookup = new Dictionary<string, (ISymbol Member, ITypeSymbol Type, bool IsWritable, bool IsInitOnly)>(
        StringComparer.OrdinalIgnoreCase);
    for (var cur = targetSymbol;
         cur != null && cur.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType);
         cur = cur.BaseType) {
      foreach (var member in cur.GetMembers()) {
        if (member.IsStatic || member is not (IFieldSymbol or IPropertySymbol)) {
          continue;
        }
        if (matchingMemberLookup.ContainsKey(member.Name)) {
          continue;
        }
        if (member is IPropertySymbol p) {
          matchingMemberLookup[member.Name] = (p, p.Type, p.SetMethod != null, p.SetMethod?.IsInitOnly == true);
        } else if (member is IFieldSymbol f && f.AssociatedSymbol == null) {
          matchingMemberLookup[member.Name] = (f, f.Type, !f.IsReadOnly, false);
        }
      }
    }

    foreach (var ctor in targetSymbol.InstanceConstructors) {
      if (ctor.IsStatic) {
        continue;
      }
      if (targetSymbol.IsRecord &&
          ctor.Parameters.Length == 1 &&
          SymbolEqualityComparer.Default.Equals(ctor.Parameters[0].Type, targetSymbol)) {
        continue;
      }

      foreach (var param in ctor.Parameters) {
        if (!param.HasAttribute<SwitchTagAttribute>()) {
          continue;
        }

        if (!seenNames.Add(param.Name)) {
          continue;
        }

        var hasProp = matchingMemberLookup.TryGetValue(param.Name, out var matchedMember);
        entries.Add((
            hasProp ? matchedMember.Member.Name : param.Name,
            param,
            hasProp ? matchedMember.Type : param.Type,
            HasPropertyOrField: hasProp,
            IsWritableMember: hasProp && matchedMember.IsWritable,
            IsInitOnly: hasProp && matchedMember.IsInitOnly,
            HasConflictingBinaryAttrs: false));
      }
    }

    if (entries.Count == 0) {
      return false;
    }

    var first = entries[0];
    var isNullable = false;
    var unwrapped = first.TypeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    if (first.TypeSymbol is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableValue) {
      unwrapped = nullableValue.TypeArguments[0];
      isNullable = true;
    } else if (first.TypeSymbol.NullableAnnotation == NullableAnnotation.Annotated) {
      isNullable = true;
    }

    var qualifiedTypeName =
        unwrapped is INamedTypeSymbol namedTarget
            ? qualifiedRelativeTo.GetQualifiedNameFromCurrentSymbol(namedTarget)
            : unwrapped.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    var effectivePre = preReadNew ?? ReadNewParser.AnalyzePreMemberParse(targetSymbol);
    var inCtor = effectivePre.CtorCandidateMemberNames.Contains(first.Name) ||
                 first.Symbol is IParameterSymbol;
    var isSettableInMutableRead = first.IsWritableMember && !first.IsInitOnly;
    var canAssignInReadNew =
        effectivePre.UsesReadNewConstruction &&
        (isSettableInMutableRead ||
         inCtor ||
         (effectivePre.TreatInitOnlyAsWritable && first.IsInitOnly));
    var hasReadOnlyError = !isSettableInMutableRead && !canAssignInReadNew;

    resolved = new ResolvedSwitchTag(
        Name: first.Name,
        TypeSymbol: first.TypeSymbol,
        QualifiedTypeName: qualifiedTypeName,
        IsNullable: isNullable,
        HasPropertyOrField: first.HasPropertyOrField,
        IsWritableMember: first.IsWritableMember,
        IsInitOnly: first.IsInitOnly,
        CanAssignInReadNew: canAssignInReadNew,
        HasMultipleSwitchTags: entries.Count > 1,
        HasConflictingBinaryAttributes: first.HasConflictingBinaryAttrs,
        HasReadOnlyError: hasReadOnlyError,
        DiagnosticSymbol: first.Symbol);
    return true;
  }

  public static HashSet<string> CollectSwitchTagMemberNames(INamedTypeSymbol targetSymbol) {
    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    for (var cur = targetSymbol;
         cur != null && cur.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType);
         cur = cur.BaseType) {
      foreach (var member in cur.GetMembers()) {
        if (!member.IsStatic &&
            member is (IFieldSymbol or IPropertySymbol) &&
            member.HasAttribute<SwitchTagAttribute>()) {
          names.Add(member.Name);
        }
      }
    }

    foreach (var ctor in targetSymbol.InstanceConstructors) {
      if (ctor.IsStatic) {
        continue;
      }
      foreach (var param in ctor.Parameters) {
        if (param.HasAttribute<SwitchTagAttribute>()) {
          names.Add(param.Name);
        }
      }
    }

    return names;
  }

  public static SwitchTagMemberModel? ParseContainerSwitchTag(
      INamedTypeSymbol containerSymbol,
      ReadNewParser.PreAnalysis preReadNew) {
    if (!TryFindSwitchTag(containerSymbol, containerSymbol, preReadNew, out var resolved) ||
        resolved == null) {
      return null;
    }

    var r = resolved.Value;
    return new SwitchTagMemberModel(
        Name: r.Name,
        QualifiedTypeName: r.QualifiedTypeName,
        IsNullable: r.IsNullable,
        HasPropertyOrField: r.HasPropertyOrField,
        IsWritableMember: r.IsWritableMember,
        IsInitOnly: r.IsInitOnly,
        CanAssignInReadNew: r.CanAssignInReadNew,
        HasMultipleSwitchTags: r.HasMultipleSwitchTags,
        HasConflictingBinaryAttributes: r.HasConflictingBinaryAttributes,
        HasReadOnlyError: r.HasReadOnlyError);
  }

  public static bool AreTypesCompatible(
      ITypeSymbol? unionTagTypeSymbol,
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      bool isUnionTagNullable,
      ITypeSymbol switchTagTypeSymbol,
      out bool needsCast) {
    needsCast = false;
    var unwrappedTarget = switchTagTypeSymbol.AsNonNullable();
    var isTargetNullable = switchTagTypeSymbol.IsNullable(out _);

    if (unionTagTypeSymbol != null) {
      var unwrappedSource = unionTagTypeSymbol.AsNonNullable();
      if (SymbolEqualityComparer.Default.Equals(unwrappedSource, unwrappedTarget)) {
        needsCast = isUnionTagNullable && !isTargetNullable;
        return true;
      }
    }

    if (tagKind == SwitchTagKind.STRING) {
      return unwrappedTarget.SpecialType == SpecialType.System_String;
    }

    if (unionTagTypeSymbol?.AsNonNullable().SpecialType == SpecialType.System_Boolean) {
      if (unwrappedTarget.SpecialType == SpecialType.System_Boolean) {
        needsCast = isUnionTagNullable && !isTargetNullable;
        return true;
      }
      return false;
    }

    if (tagKind is SwitchTagKind.INTEGER or SwitchTagKind.ENUM) {
      if (unwrappedTarget.TypeKind == TypeKind.Enum || IsIntegralSpecialType_(unwrappedTarget.SpecialType)) {
        // Two different enum types shouldn't silently convert without going through integral type.
        if (unionTagTypeSymbol?.AsNonNullable().TypeKind == TypeKind.Enum &&
            unwrappedTarget.TypeKind == TypeKind.Enum &&
            !SymbolEqualityComparer.Default.Equals(unionTagTypeSymbol.AsNonNullable(), unwrappedTarget)) {
          return false;
        }
        needsCast = true;
        return true;
      }

      if (unwrappedTarget.SpecialType is SpecialType.System_Single or SpecialType.System_Double &&
          unionTagTypeSymbol?.AsNonNullable().SpecialType is SpecialType.System_Single or SpecialType.System_Double) {
        needsCast = !SymbolEqualityComparer.Default.Equals(
            unionTagTypeSymbol.AsNonNullable(),
            unwrappedTarget);
        return true;
      }
    }

    return false;
  }

  private static bool IsIntegralSpecialType_(SpecialType sp)
    => sp is SpecialType.System_SByte
          or SpecialType.System_Byte
          or SpecialType.System_Int16
          or SpecialType.System_UInt16
          or SpecialType.System_Int32
          or SpecialType.System_UInt32
          or SpecialType.System_Int64
          or SpecialType.System_UInt64
          or SpecialType.System_Char;
}
