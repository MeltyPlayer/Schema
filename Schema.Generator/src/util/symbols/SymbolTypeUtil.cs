using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary;
using schema.binary.parser;
using schema.util.asserts;
using schema.util.diagnostics;


namespace schema.util.symbols;

public static class SymbolTypeUtil {
  public static INamedTypeSymbol[] GetDeclaringTypesDownward(
      this ISymbol type) {
    var count = 0;
    for (var dt = type.ContainingType; dt != null; dt = dt.ContainingType) {
      count++;
    }

    if (count == 0) {
      return [];
    }

    var result = new INamedTypeSymbol[count];
    var idx = count;
    for (var dt = type.ContainingType; dt != null; dt = dt.ContainingType) {
      result[--idx] = dt;
    }

    return result;
  }

  public static string GetGenericParameters(
      this IReadOnlyList<ITypeParameterSymbol> typeParameters)
    => new StringBuilder()
       .AppendGenericParameters(typeParameters)
       .ToString();

  public static StringBuilder AppendGenericParameters(
      this StringBuilder sb,
      IReadOnlyList<ITypeParameterSymbol> typeParameters) {
    if (typeParameters.Count <= 0) {
      return sb;
    }

    sb.Append("<");
    for (var i = 0; i < typeParameters.Count; ++i) {
      if (i > 0) {
        sb.Append(", ");
      }

      var typeParameter = typeParameters[i];
      sb.Append(typeParameter.Name.EscapeKeyword());
    }

    sb.Append(">");

    return sb;
  }

  public static StringBuilder AppendGenericArgumentsFor(
      this StringBuilder sb,
      ITypeSymbol sourceSymbol,
      ITypeSymbol referencedSymbol,
      Func<ITypeSymbol, ISymbol?, string>? convertName = null,
      Func<ITypeSymbol, IEnumerable<string>>? getNamespaceParts = null) {
    if (referencedSymbol.IsGeneric(out var typeParameters,
                                   out var typeArguments)) {
      sb.Append("<");
      for (var i = 0; i < typeArguments.Length; ++i) {
        if (i > 0) {
          sb.Append(", ");
        }

        var typeArgument = typeArguments[i];
        sb.Append(sourceSymbol.GetQualifiedNameFromCurrentSymbol(
                      typeArgument,
                      typeParameters[i],
                      convertName,
                      getNamespaceParts));
      }

      sb.Append(">");
    }

    return sb;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static StringBuilder AppendSymbolQualifiers(
      this StringBuilder sb,
      INamedTypeSymbol typeSymbol) {
    if (typeSymbol.IsStatic) {
      sb.Append("static ");
    }

    var accessibility = IsFileLocal_(typeSymbol)
        ? "file"
        : SymbolTypeUtil.AccessibilityToModifier(
            typeSymbol.DeclaredAccessibility);
    if (accessibility.Length > 0) {
      sb.Append(accessibility).Append(' ');
    }

    if (typeSymbol is { IsAbstract: true, TypeKind: TypeKind.Class }) {
      sb.Append("abstract ");
    }

    if (typeSymbol is { IsReadOnly: true, TypeKind: TypeKind.Struct }) {
      sb.Append("readonly ");
    }

    return sb.Append("partial ")
             .Append(typeSymbol.TypeKind switch {
                 TypeKind.Class => typeSymbol.IsRecord ? "record" : "class",
                 TypeKind.Struct => typeSymbol.IsRecord
                     ? "record struct"
                     : "struct",
                 TypeKind.Interface => "interface"
             });
  }

  private static bool IsFileLocal_(INamedTypeSymbol typeSymbol) {
    foreach (var r in typeSymbol.DeclaringSyntaxReferences) {
      if (r.GetSyntax() is BaseTypeDeclarationSyntax typeDecl) {
        foreach (var m in typeDecl.Modifiers) {
          if (m.Text == "file") {
            return true;
          }
        }
      }
    }
    return false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static string AccessibilityToModifier(Accessibility accessibility)
    => accessibility switch {
        Accessibility.NotApplicable         => "",
        Accessibility.Private               => "private",
        Accessibility.ProtectedAndInternal  => "private protected",
        Accessibility.Protected             => "protected",
        Accessibility.Internal              => "internal",
        Accessibility.ProtectedOrInternal   => "protected internal",
        Accessibility.Public                => "public",
        _ => throw new ArgumentOutOfRangeException(
            nameof(accessibility),
            accessibility,
            null)
    };

  public static string GetRefKindString(this RefKind refKind)
    => (int) refKind switch {
        (int) RefKind.In  => "in",
        (int) RefKind.Out => "out",
        (int) RefKind.Ref => "ref",
        4                 => "ref readonly",
        _                 => "",
    };

  public static string GetQualifiedNameFromCurrentSymbol(
      this ITypeSymbol sourceSymbol,
      ITypeSymbol referencedSymbol)
    => sourceSymbol.GetQualifiedNameFromCurrentSymbol(referencedSymbol, null);

  public static string GetQualifiedNameFromCurrentSymbol(
      this ITypeSymbol sourceSymbol,
      ITypeSymbol referencedSymbol,
      ISymbol? symbolForChecks,
      Func<ITypeSymbol, ISymbol?, string>? convertName = null,
      Func<ITypeSymbol, IEnumerable<string>?>? getNamespaceParts = null) {
    if (referencedSymbol.NullableAnnotation != NullableAnnotation.Annotated &&
        referencedSymbol is IArrayTypeSymbol) {
      var arraySuffix = new StringBuilder();
      var current = referencedSymbol;
      while (current is IArrayTypeSymbol arraySymbol &&
             (arraySuffix.Length == 0 ||
              arraySymbol.NullableAnnotation != NullableAnnotation.Annotated)) {
        arraySuffix.Append('[');
        if (arraySymbol.Rank > 1) {
          arraySuffix.Append(',', arraySymbol.Rank - 1);
        }
        arraySuffix.Append(']');
        current = arraySymbol.ElementType;
      }

      return
          $"{sourceSymbol.GetQualifiedNameFromCurrentSymbol(current, null, convertName, getNamespaceParts)}{arraySuffix}";
    }

    if (referencedSymbol.IsNullable(out var nullableType)) {
      if (referencedSymbol.IsType(typeof(Nullable<>))) {
        var referencedNamedTypeSymbol
            = Asserts.AsA<INamedTypeSymbol>(referencedSymbol);
        var typeArgument = referencedNamedTypeSymbol.TypeArguments.Single();
        var typeParameter = referencedNamedTypeSymbol.TypeParameters.Single();

        return
            $"{sourceSymbol.GetQualifiedNameFromCurrentSymbol(typeArgument, typeParameter, convertName, getNamespaceParts)}?";
      } else {
        return
            $"{sourceSymbol.GetQualifiedNameFromCurrentSymbol(nullableType, null, convertName, getNamespaceParts)}?";
      }
    }

    if (referencedSymbol.IsPrimitive(out var primitiveType) &&
        !referencedSymbol.IsEnum(out _) &&
        primitiveType is not (SchemaPrimitiveType.Decimal
                           or SchemaPrimitiveType.SystemHalf
                           or SchemaPrimitiveType.Int128
                           or SchemaPrimitiveType.UInt128)) {
      // TODO: Is there a built-in for this?
      return primitiveType switch {
          SchemaPrimitiveType.Boolean => "bool",
          SchemaPrimitiveType.SByte   => "sbyte",
          SchemaPrimitiveType.Byte    => "byte",
          SchemaPrimitiveType.Int16   => "short",
          SchemaPrimitiveType.UInt16  => "ushort",
          SchemaPrimitiveType.Int32   => "int",
          SchemaPrimitiveType.UInt32  => "uint",
          SchemaPrimitiveType.Int64   => "long",
          SchemaPrimitiveType.UInt64  => "ulong",
          SchemaPrimitiveType.Single  => "float",
          SchemaPrimitiveType.Double  => "double",
          SchemaPrimitiveType.Char    => "char",
      };
    }

    if (referencedSymbol.IsString()) {
      return "string";
    }

    if (referencedSymbol.IsGenericTypeParameter(out _)) {
      return referencedSymbol.Name.EscapeKeyword();
    }

    if (referencedSymbol.IsType(typeof(void))) {
      return "void";
    }

    var sb = new StringBuilder();

    if (referencedSymbol.IsTuple(out var tupleElements)) {
      sb.Append("(");

      var genericArguments = tupleElements.ToArray();
      for (var i = 0; i < genericArguments.Length; ++i) {
        if (i > 0) {
          sb.Append(", ");
        }

        var tupleElement = genericArguments[i];
        var tupleItemName = tupleElement.Name;
        var tupleItemType = tupleElement.Type;
        sb.Append(sourceSymbol
                      .GetQualifiedNameFromCurrentSymbol(
                          tupleItemType,
                          null,
                          convertName,
                          getNamespaceParts));
        if (tupleItemName.Length > 0 && tupleItemName != $"Item{1 + i}") {
          sb.Append(" ");
          sb.Append(tupleItemName.EscapeKeyword());
        }
      }

      sb.Append(")");

      return sb.ToString();
    }

    var currentNamespace = sourceSymbol.GetContainingNamespaceArray_();
    var referencedNamespace = getNamespaceParts != null
        ? getNamespaceParts(referencedSymbol)?.Select(EscapeKeyword).ToArray()
        : referencedSymbol.GetContainingNamespaceArray_();

    string mergedNamespaceText;
    if ((currentNamespace?.Length ?? 0) == 0 &&
        (referencedNamespace?.Length ?? 0) == 0) {
      mergedNamespaceText = "";
    } else if ((currentNamespace?.Length ?? 0) == 0) {
      mergedNamespaceText = $"{string.Join(".", referencedNamespace)}.";
    } else if (referencedNamespace == null) {
      mergedNamespaceText = $"{string.Join(".", currentNamespace)}.";
    } else if (referencedNamespace.Length == 0) {
      mergedNamespaceText = "global::";
    } else {
      bool allMatching = true;
      for (var i = 0;
           i < Math.Min(currentNamespace.Length, referencedNamespace.Length);
           ++i) {
        if (currentNamespace[i] != referencedNamespace[i]) {
          allMatching = false;
          break;
        }
      }

      var namespaces = new List<string>();
      var matching = allMatching;
      for (var i = 0; i < referencedNamespace.Length; ++i) {
        if (matching &&
            i >= currentNamespace.Length ||
            (i < referencedNamespace.Length &&
             i < currentNamespace.Length &&
             referencedNamespace[i] != currentNamespace[i])) {
          matching = false;
        }

        if (!matching) {
          namespaces.Add(referencedNamespace[i]);
        }
      }

      var prefix = "";
      if (namespaces.Count > 0 &&
          namespaces.Count == referencedNamespace.Length) {
        var rootIdentifier = namespaces[0];
        var skipCount = referencedNamespace[0] == currentNamespace[0] ? 1 : 0;
        if (currentNamespace.Skip(skipCount).Contains(rootIdentifier) ||
            sourceSymbol.GetDeclaringTypesDownward()
                        .Append(sourceSymbol)
                        .Any(t => t.Name.EscapeKeyword() == rootIdentifier)) {
          prefix = "global::";
        }
      }

      mergedNamespaceText = namespaces.Count > 0
          ? $"{prefix}{string.Join(".", namespaces)}."
          : "";
    }

    sb.Append(mergedNamespaceText);

    foreach (var container in referencedSymbol.GetDeclaringTypesDownward()) {
      sb.Append(container.Name.EscapeKeyword());
      sb.AppendGenericArgumentsFor(
          sourceSymbol,
          container,
          convertName,
          getNamespaceParts);
      sb.Append('.');
    }

    sb.Append(convertName != null
                  ? convertName(referencedSymbol, symbolForChecks)
                  : referencedSymbol.Name.EscapeKeyword());

    sb.AppendGenericArgumentsFor(sourceSymbol,
                                 referencedSymbol,
                                 convertName,
                                 getNamespaceParts);

    return sb.ToString();
  }


  internal static bool TryGetMemberRelativeToAnother(
      IDiagnosticReporter diagnosticReporter,
      IBetterSymbol<INamedTypeSymbol> containerTypeSymbol,
      string otherMemberName,
      string thisMemberNameForFirstPass,
      bool assertOrder,
      out IBetterSymbol memberSymbol,
      out ITypeSymbol memberTypeSymbol,
      out ITypeInfo memberTypeInfo)
    => AccessChainUtil.TryGetAccessChainForRelativeMember(
        diagnosticReporter,
        containerTypeSymbol,
        otherMemberName,
        thisMemberNameForFirstPass,
        assertOrder,
        false,
        out _,
        out memberSymbol,
        out memberTypeSymbol,
        out memberTypeInfo);

  public static string EscapeKeyword(this string text)
    => !text.IsKeyword() ? text : $"@{text}";

  public static bool IsKeyword(this string text)
    => text is "abstract"
               or "as"
               or "base"
               or "bool"
               or "break"
               or "byte"
               or "case"
               or "catch"
               or "char"
               or "checked"
               or "class"
               or "const"
               or "continue"
               or "decimal"
               or "default"
               or "delegate"
               or "do"
               or "double"
               or "else"
               or "enum"
               or "event"
               or "explicit"
               or "extern"
               or "false"
               or "finally"
               or "fixed"
               or "float"
               or "for"
               or "foreach"
               or "goto"
               or "if"
               or "implicit"
               or "in"
               or "int"
               or "interface"
               or "internal"
               or "is"
               or "lock"
               or "long"
               or "namespace"
               or "new"
               or "null"
               or "object"
               or "operator"
               or "out"
               or "override"
               or "params"
               or "private"
               or "protected"
               or "public"
               or "readonly"
               or "ref"
               or "return"
               or "sbyte"
               or "sealed"
               or "short"
               or "sizeof"
               or "stackalloc"
               or "static"
               or "string"
               or "struct"
               or "switch"
               or "this"
               or "throw"
               or "true"
               or "try"
               or "typeof"
               or "uint"
               or "ulong"
               or "unchecked"
               or "unsafe"
               or "ushort"
               or "using"
               or "virtual"
               or "void"
               or "volatile"
               or "while";

  /// <summary>Returns whether a property has a <c>partial</c> modifier in source.</summary>
  public static bool IsPartial(this IPropertySymbol propSymbol)
    => propSymbol.DeclaringSyntaxReferences.Any(
        r => r.GetSyntax() is PropertyDeclarationSyntax propDecl &&
             propDecl.Modifiers.Any(
                 m => m.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.PartialKeyword)));
}