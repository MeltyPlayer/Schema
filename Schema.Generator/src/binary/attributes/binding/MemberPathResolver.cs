using System.Collections.Generic;

using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.attributes;

internal readonly record struct RwMemberPathWalkResult(
    bool Resolved,
    bool IsViaInject,
    bool IsTargetReadOnlyOrIgnored,
    string TargetTypeKey,
    string TargetMemberName);

/// <summary>
///   Shared non-diagnostic member-path traversal utilities used across validators
///   and dependency graph extractors.
/// </summary>
internal static class MemberPathResolver {
  public static bool TryResolveMemberPath(
      IBetterSymbol anchorMemberSymbol,
      string rawPath,
      out IBetterSymbol resolvedSymbol,
      out ITypeInfo? resolvedTypeInfo) {
    resolvedSymbol = null!;
    resolvedTypeInfo = null;
    if (string.IsNullOrWhiteSpace(rawPath)) {
      return false;
    }

    var currentType = anchorMemberSymbol.Symbol.ContainingType;
    var typeInfoParser = TypeInfoParser.Instance;
    var segments = rawPath.Split('.');
    for (var i = 0; i < segments.Length; ++i) {
      if (currentType == null) {
        return false;
      }

      if (!anchorMemberSymbol.SymbolCache
                             .FromType(currentType)
                             .TryGetMember(segments[i], out var segMemberSymbol)) {
        return false;
      }

      typeInfoParser.ParseMember(
          segMemberSymbol.Symbol,
          out var segTypeSymbol,
          out var segTypeInfo);

      if (i == segments.Length - 1) {
        resolvedSymbol = segMemberSymbol;
        resolvedTypeInfo = segTypeInfo;
        return true;
      }

      if (segTypeInfo is ITupleTypeInfo) {
        return false;
      }

      currentType = segTypeSymbol as INamedTypeSymbol;
    }

    return false;
  }

  public static RwMemberPathWalkResult WalkMemberPathForRw(
      INamedTypeSymbol containerSymbol,
      string path,
      HashSet<string>? scopeTrackedTypeKeys = null) {
    var currentType = containerSymbol;
    var isViaInject = false;
    var segments = path.Split('.');
    for (var i = 0; i < segments.Length; ++i) {
      var seg = segments[i];
      ISymbol? foundMember = null;
      foreach (var m in currentType.GetInstanceMembers()) {
        if (m is (IFieldSymbol or IPropertySymbol) && m.Name == seg) {
          foundMember = m;
        }
      }

      if (foundMember == null) {
        return default;
      }

      if (foundMember.HasAttribute(typeof(InjectFromContextAttribute))) {
        isViaInject = true;
      }

      var memberType = foundMember switch {
          IFieldSymbol f    => f.Type,
          IPropertySymbol p => p.Type,
          _                 => null,
      };
      if (memberType == null) {
        return default;
      }

      if (i == segments.Length - 1) {
        var hasSetter = foundMember switch {
            IFieldSymbol f    => !f.IsReadOnly,
            IPropertySymbol p => p.SetMethod is { IsInitOnly: false },
            _                 => false,
        };
        var isMutableInPlace =
            !hasSetter && IsMutableInPlaceReferenceType_(memberType);
        var isTargetReadOnlyOrIgnored =
            foundMember.HasAttribute(typeof(IgnoreAttribute)) ||
            (!hasSetter && !isMutableInPlace);
        var targetTypeKey = currentType.GetFullyQualifiedKey();
        if (i > 0) {
          scopeTrackedTypeKeys?.Add(targetTypeKey);
        }

        return new RwMemberPathWalkResult(
            Resolved: true,
            IsViaInject: isViaInject,
            IsTargetReadOnlyOrIgnored: isTargetReadOnlyOrIgnored,
            TargetTypeKey: targetTypeKey,
            TargetMemberName: foundMember.Name);
      }

      var unwrapped = memberType.WithNullableAnnotation(NullableAnnotation.None);
      if (unwrapped.IsTuple(out _) || unwrapped is not INamedTypeSymbol nextNamed) {
        return default;
      }

      if (scopeTrackedTypeKeys != null) {
        scopeTrackedTypeKeys.Add(nextNamed.GetFullyQualifiedKey());
        if (nextNamed.IsGenericType) {
          scopeTrackedTypeKeys.Add(
              nextNamed.ConstructedFrom.GetFullyQualifiedKey());
        }
      }

      currentType = nextNamed;
    }

    return default;
  }

  private static bool IsMutableInPlaceReferenceType_(ITypeSymbol typeSymbol) {
    var unwrapped = typeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    if (unwrapped.SpecialType == SpecialType.System_String ||
        unwrapped is IArrayTypeSymbol ||
        unwrapped.IsValueType) {
      return false;
    }

    if (unwrapped is INamedTypeSymbol named) {
      if (named.IsSequence(out _, out var sequenceType)) {
        return !sequenceType.IsConstLength();
      }

      if (named.OriginalDefinition.ToDisplayString() ==
          "System.Collections.Generic.IReadOnlyCollection<T>") {
        return false;
      }

      if (named.TypeKind is TypeKind.Class or TypeKind.Interface) {
        return true;
      }
    }

    return false;
  }
}

