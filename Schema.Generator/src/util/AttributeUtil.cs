using System;
using System.Globalization;
using System.Linq;
using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.util.asserts;


namespace schema.util;

public static class AttributeUtil {
  public static TAttribute Instantiate<TAttribute>(
      this AttributeData attributeData,
      ISymbol attachedSymbol)
    => Asserts.AsA<TAttribute>(
        attributeData.Instantiate(typeof(TAttribute), attachedSymbol));

  public static Attribute Instantiate(
      this AttributeData attributeData,
      Type attributeType,
      ISymbol attachedSymbol) {
    var parameters = attributeData.AttributeConstructor.Parameters;

    var constructor =
        attributeType.GetConstructors()
                     .FirstOrDefault(c => {
                                       var cParameters = c.GetParameters();
                                       if (cParameters.Length !=
                                           parameters.Length) {
                                         return false;
                                       }

                                       for (var i = 0;
                                            i < parameters.Length;
                                            ++i) {
                                         if (parameters[i].Name !=
                                             cParameters[i].Name) {
                                           return false;
                                         }
                                       }

                                       return true;
                                     });
    if (constructor == null) {
      throw new Exception($"Failed to find constructor for {attributeType}");
    }

    var attributeSyntax =
        attributeData.ApplicationSyntaxReference?.GetSyntax() as
            AttributeSyntax;
    var constructorArgSyntaxes =
        attributeSyntax?.ArgumentList?.Arguments
                        .Where(arg => arg.NameEquals == null)
                        .ToArray();

    ISymbol parentType;
    if (attachedSymbol is IMethodSymbol or IFieldSymbol or IPropertySymbol) {
      parentType = attachedSymbol.ContainingType;
    } else {
      parentType = attachedSymbol;
    }

    var expectedParameterCount = constructor.GetParameters().Length;
    var arguments =
        attributeData
            .ConstructorArguments
            .Select((a, i) => GetConstructorArgumentValue_(
                        a,
                        i,
                        parameters[i].Name,
                        constructorArgSyntaxes,
                        parentType))
            .Concat(
                Enumerable.Repeat(Type.Missing,
                                  Math.Max(0,
                                           expectedParameterCount -
                                           attributeData.ConstructorArguments
                                               .Length)))
            .ToArray();

   return Asserts.AsA<Attribute>(constructor.Invoke(
        BindingFlags.OptionalParamBinding |
        BindingFlags.InvokeMethod |
        BindingFlags.CreateInstance,
        null,
        arguments,
        CultureInfo.InvariantCulture));
  }

  private static object? GetConstructorArgumentValue_(
      TypedConstant argument,
      int index,
      string parameterName,
      AttributeArgumentSyntax[]? constructorArgSyntaxes,
      ISymbol parentType) {
    if (argument.Value is not string stringValue) {
      return argument.Value;
    }

    var matchingArgSyntax =
        constructorArgSyntaxes?.FirstOrDefault(
            arg => arg.NameColon?.Name.Identifier.ValueText == parameterName) ??
        (constructorArgSyntaxes != null &&
         index < constructorArgSyntaxes.Length &&
         constructorArgSyntaxes[index].NameColon == null
            ? constructorArgSyntaxes[index]
            : null);

    var exprText = matchingArgSyntax?.Expression.ToString().Trim();
    if (exprText != null &&
        exprText.StartsWith("nameof(", StringComparison.Ordinal) &&
        exprText.EndsWith(")")) {
      return NameofUtil.GetChainedAccessFromCallerArgumentExpression(
          parentType,
          exprText);
    }

    return stringValue;
  }
}