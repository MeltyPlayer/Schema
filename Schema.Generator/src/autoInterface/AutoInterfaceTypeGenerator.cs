using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.parser;
using schema.util.generators;
using schema.util.symbols;
using schema.util.text;


namespace schema.autoInterface;

public sealed record InterfaceGenerationModel(
    TypeDeclarationModel Type,
    string ClassDeclarationLine,
    string InterfaceAccessibilityModifier,
    string InterfaceHeader,
    EquatableArray<string> MemberDeclarations);

[Generator(LanguageNames.CSharp)]
public class AutoInterfaceTypeGenerator
    : BNamedTypesWithAttributeGenerator<GenerateInterfaceAttribute,
        InterfaceGenerationModel> {
  private static readonly TypeInfoParser parser_ = new();

  internal override InterfaceGenerationModel ParseModel(
      INamedTypeSymbol symbol,
      SemanticModel semanticModel,
      TypeDeclarationSyntax syntax)
    => ParseModel_(symbol, semanticModel, syntax);

  internal override IEnumerable<(string fileName, string source)>
      GenerateSourcesForModel(InterfaceGenerationModel model) {
    yield return ($"{model.Type.UniqueGeneratorName}_interface.g",
                  GenerateSource(model));
  }

  public string GenerateSourceForNamedType(INamedTypeSymbol typeSymbol,
                                           SemanticModel semanticModel,
                                           TypeDeclarationSyntax syntax)
    => GenerateSource(ParseModel_(typeSymbol, semanticModel, syntax));

  private static InterfaceGenerationModel ParseModel_(
      INamedTypeSymbol typeSymbol,
      SemanticModel semanticModel,
      TypeDeclarationSyntax syntax) {
    var interfaceName = typeSymbol.GetInterfaceName();
    var context = new GeneratorUtilContext(
        new Dictionary<(string name, int arity), IEnumerable<string>?> {
            [(interfaceName, typeSymbol.Arity)] =
                typeSymbol.GetContainingNamespaces(),
        });

    var classDeclarationLine =
        typeSymbol.GetQualifiersAndNameAndGenericParametersFor() +
        " : " +
        typeSymbol.GetNameAndGenericParametersFor(interfaceName);

    var interfaceMembers
        = parser_
          .ParseMembers(typeSymbol)
          .Where(parsedMember => {
            var (parseStatus, memberSymbol, _, _) = parsedMember;

            if (memberSymbol.IsImplicitlyDeclared) {
              return false;
            }

            if (memberSymbol.DeclaringSyntaxReferences.Length == 0) {
              return false;
            }

            if (parseStatus ==
                TypeInfoParser.ParseStatus
                              .NOT_A_FIELD_OR_PROPERTY_OR_METHOD) {
              return false;
            }

            if (memberSymbol.DeclaredAccessibility != Accessibility.Public) {
              return false;
            }

            if (memberSymbol is IFieldSymbol) {
              return false;
            }

            if (memberSymbol is IPropertySymbol prop &&
                prop.GetMethod?.DeclaredAccessibility != Accessibility.Public &&
                prop.SetMethod?.DeclaredAccessibility != Accessibility.Public) {
              return false;
            }

            if (memberSymbol is IMethodSymbol {
                    MethodKind: not MethodKind.Ordinary
                }) {
              return false;
            }

            return true;
          })
          .Select(parsedMember => parsedMember.Item2)
          .ToArray();

    var accessibilityModifier = SymbolTypeUtil.AccessibilityToModifier(
        typeSymbol.DeclaredAccessibility);

    var blockPrefix = interfaceName;
    blockPrefix += typeSymbol.GetGenericParametersWithVariance();
    var parentInterfaceNames =
        typeSymbol.Interfaces
                  .Select(i => typeSymbol
                              .GetQualifiedNameAndGenericsOrReadOnlyFromCurrentSymbol(
                                  i,
                                  semanticModel,
                                  syntax))
                  .ToArray();
    if (parentInterfaceNames.Length > 0) {
      blockPrefix += " : " + string.Join(", ", parentInterfaceNames);
    }

    blockPrefix += typeSymbol.GetTypeConstraintsOrReadonly(
        typeSymbol.TypeParameters,
        semanticModel,
        syntax,
        context);

    var memberLines = new List<string>(interfaceMembers.Length);
    foreach (var memberSymbol in interfaceMembers) {
      memberLines.Add(FormatMemberLine_(typeSymbol,
                                        memberSymbol,
                                        semanticModel,
                                        syntax,
                                        context));
    }

    return new InterfaceGenerationModel(
        TypeDeclarationModel.FromSymbol(typeSymbol),
        classDeclarationLine,
        accessibilityModifier,
        blockPrefix,
        memberLines.ToEquatableArray());
  }

  private static string GenerateSource(InterfaceGenerationModel model) {
    var sb = new StringBuilder();
    using var sw = new SourceWriter(new StringWriter(sb));

    sw.WriteNamespaceAndParentTypeBlocks(
        model.Type,
        () => {
          // Class
          sw.Write(model.ClassDeclarationLine).WriteLine(";");
          sw.WriteLine("");

          // Interface
          sw.WriteLine("#nullable enable");
          if (model.InterfaceAccessibilityModifier.Length > 0) {
            sw.Write(model.InterfaceAccessibilityModifier).Write(" ");
          }
          sw.Write("interface ");

          if (model.MemberDeclarations.IsEmpty) {
            sw.Write(model.InterfaceHeader).WriteLine(";");
          } else {
            sw.EnterBlock(model.InterfaceHeader);
            foreach (var memberLine in model.MemberDeclarations) {
              sw.Write("public ").WriteLine(memberLine);
            }
            sw.ExitBlock();
          }
        });

    return sb.ToString();
  }

  private static string FormatMemberLine_(
      INamedTypeSymbol typeSymbol,
      ISymbol memberSymbol,
      SemanticModel semanticModel,
      TypeDeclarationSyntax syntax,
      GeneratorUtilContext context) {
    var sb = new StringBuilder();
    using var sw = new SourceWriter(new StringWriter(sb));
    switch (memberSymbol) {
      case IPropertySymbol propertySymbol: {
        var memberTypeSymbol = propertySymbol.Type;

        sw.Write(
              typeSymbol
                  .GetQualifiedNameAndGenericsOrReadOnlyFromCurrentSymbol(
                      memberTypeSymbol,
                      semanticModel,
                      syntax,
                      propertySymbol))
          .Write(" ");

        var isIndexer = propertySymbol.IsIndexer;
        if (!isIndexer) {
          sw.Write(memberSymbol.Name.EscapeKeyword());
        } else {
          var indexerParameterSymbols = propertySymbol.Parameters;
          sw.Write("this[");
          for (var i = 0; i < indexerParameterSymbols.Length; ++i) {
            if (i > 0) {
              sw.Write(", ");
            }

            var parameterSymbol = indexerParameterSymbols[i];
            sw.Write(
                  typeSymbol.GetQualifiedNameAndGenericsFromCurrentSymbol(
                      parameterSymbol.Type,
                      semanticModel,
                      syntax,
                      parameterSymbol))
              .Write(" ")
              .Write(parameterSymbol.Name.EscapeKeyword());
          }

          sw.Write("]");
        }

        sw.Write(" { ");
        if (propertySymbol.GetMethod is {
                DeclaredAccessibility: Accessibility.Public
            }) {
          sw.Write("get; ");
        }
        if (propertySymbol.SetMethod is {
                DeclaredAccessibility: Accessibility.Public
            } setMethod) {
          sw.Write(setMethod.IsInitOnly ? "init; " : "set; ");
        }
        sw.Write("}");
        return sb.ToString();
      }
      case IMethodSymbol methodSymbol: {
        var memberTypeSymbol = methodSymbol.ReturnType;

        IPropertySymbol? associatedPropertySymbol
            = methodSymbol.AssociatedSymbol as IPropertySymbol;
        sw.Write(
              typeSymbol
                  .GetQualifiedNameAndGenericsOrReadOnlyFromCurrentSymbol(
                      memberTypeSymbol,
                      semanticModel,
                      syntax,
                      (ISymbol?) associatedPropertySymbol ?? memberSymbol))
          .Write(" ");

        var accessName = memberSymbol.Name.EscapeKeyword();
        sw.Write(accessName);
        sw.Write(methodSymbol.TypeParameters
                             .GetGenericParameters());
        sw.Write("(");

        for (var i = 0; i < methodSymbol.Parameters.Length; ++i) {
          if (i > 0) {
            sw.Write(", ");
          }

          var parameterSymbol = methodSymbol.Parameters[i];
          if (parameterSymbol.IsParams) {
            sw.Write("params ");
          }

          var refKindString = parameterSymbol.RefKind.GetRefKindString();
          if (refKindString.Length > 0) {
            sw.Write(refKindString).Write(" ");
          }

          sw.Write(
                typeSymbol.GetQualifiedNameAndGenericsFromCurrentSymbol(
                    parameterSymbol.Type,
                    semanticModel,
                    syntax,
                    parameterSymbol))
            .Write(" ")
            .Write(parameterSymbol.Name.EscapeKeyword());


          if (parameterSymbol.HasExplicitDefaultValue) {
            sw.Write(" = ")
              .Write(FormatExplicitDefaultValue_(typeSymbol, parameterSymbol));
          }
        }

        sw.Write(")");

        sw.Write(typeSymbol.GetTypeConstraintsOrReadonly(
                     methodSymbol.TypeParameters,
                     semanticModel,
                     syntax,
                     context));

        sw.Write(";");
        return sb.ToString();
      }
      default:
        throw new NotSupportedException();
    }
  }

  private static string FormatExplicitDefaultValue_(
      ITypeSymbol sourceSymbol,
      IParameterSymbol parameterSymbol) {
    var defaultValueType = parameterSymbol.Type.UnwrapNullable();
    var explicitDefaultValue = parameterSymbol.ExplicitDefaultValue;
    if (defaultValueType.IsEnum(out _) && explicitDefaultValue != null) {
      var enumTypeName =
          sourceSymbol.GetQualifiedNameFromCurrentSymbol(defaultValueType);
      var numericText = explicitDefaultValue is IFormattable formattableEnum
          ? formattableEnum.ToString(null, CultureInfo.InvariantCulture)
          : explicitDefaultValue.ToString() ?? "0";
      return numericText.StartsWith("-", StringComparison.Ordinal)
          ? $"({enumTypeName}) ({numericText})"
          : $"({enumTypeName}) {numericText}";
    }

    return explicitDefaultValue switch {
        null => parameterSymbol.Type.IsValueType &&
                !parameterSymbol.Type.IsNullable(out _)
            ? "default"
            : "null",
        char charValue => SymbolDisplay.FormatLiteral(charValue, quote: true),
        string stringValue => SymbolDisplay.FormatLiteral(stringValue,
                                                          quote: true),
        bool boolValue => boolValue ? "true" : "false",
        float floatValue when float.IsNaN(floatValue) => "float.NaN",
        float floatValue when float.IsPositiveInfinity(floatValue)
            => "float.PositiveInfinity",
        float floatValue when float.IsNegativeInfinity(floatValue)
            => "float.NegativeInfinity",
        float floatValue
            => $"{floatValue.ToString("R", CultureInfo.InvariantCulture)}f",
        double doubleValue when double.IsNaN(doubleValue) => "double.NaN",
        double doubleValue when double.IsPositiveInfinity(doubleValue)
            => "double.PositiveInfinity",
        double doubleValue when double.IsNegativeInfinity(doubleValue)
            => "double.NegativeInfinity",
        double doubleValue
            => doubleValue.ToString("R", CultureInfo.InvariantCulture),
        decimal decimalValue
            => $"{decimalValue.ToString(CultureInfo.InvariantCulture)}m",
        IFormattable formattable
            => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => explicitDefaultValue.ToString() ?? "null",
    };
  }
}

internal static class InterfaceGeneratorUtil {
  public static string GetInterfaceName(
      this ITypeSymbol typeSymbol) {
    var baseName = typeSymbol.Name;
    if (baseName.Length >= 2) {
      if (baseName[1] is < 'a' or > 'z') {
        var firstChar = baseName[0];
        if (firstChar == 'B' && typeSymbol.IsAbstractClass()) {
          baseName = baseName.Substring(1);
        }
      }
    }

    return $"I{baseName}";
  }
}