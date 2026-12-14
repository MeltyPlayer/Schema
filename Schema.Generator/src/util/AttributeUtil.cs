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

  public static Attribute? Instantiate(
      this AttributeData attributeData,
      Type attributeType,
      ISymbol attachedSymbol) {
    if (attributeData.AttributeConstructor == null) {
      return null;
    }

    var isGenericAttr =
        attributeData.AttributeClass is {
            IsGenericType: true,
            TypeArguments.Length: >= 1
        };
    var hasTypeofArg0 =
        !isGenericAttr &&
        attributeData.ConstructorArguments.Length > 0 &&
        attributeData.ConstructorArguments[0].Kind == TypedConstantKind.Type;

    var parameters = attributeData.AttributeConstructor.Parameters;

    ConstructorInfo? constructor;
    object? wireEnumArg0 = null;
    if (isGenericAttr || hasTypeofArg0) {
      var targetWireTypeSymbol = isGenericAttr
          ? attributeData.AttributeClass!.TypeArguments[0]
          : attributeData.ConstructorArguments[0].Value as ITypeSymbol;

      var isNumberFormat =
          attributeType == typeof(schema.binary.attributes.NumberFormatAttribute);
      var targetEnumType = isNumberFormat
          ? typeof(schema.binary.NumberType)
          : typeof(schema.binary.IntegerType);
      if (isNumberFormat) {
        schema.binary.WireTypeSymbolConverter.TryToNumberType(
            targetWireTypeSymbol,
            out var numberType);
        wireEnumArg0 = numberType;
      } else {
        schema.binary.WireTypeSymbolConverter.TryToIntegerType(
            targetWireTypeSymbol,
            out var integerType);
        wireEnumArg0 = integerType;
      }

      var expectedTailParamOffset = isGenericAttr ? 0 : 1;
      var expectedTailCount = parameters.Length - expectedTailParamOffset;
      constructor =
          attributeType.GetConstructors()
                       .FirstOrDefault(c => {
                                         var cParameters = c.GetParameters();
                                         if (cParameters.Length !=
                                             1 + expectedTailCount ||
                                             cParameters[0].ParameterType !=
                                             targetEnumType) {
                                           return false;
                                         }

                                         for (var i = 0;
                                              i < expectedTailCount;
                                              ++i) {
                                           if (parameters[expectedTailParamOffset + i].Name !=
                                               cParameters[1 + i].Name) {
                                             return false;
                                           }
                                         }

                                         return true;
                                       });
    } else {
      constructor =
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
    }

    if (constructor == null) {
      return null;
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
    object?[] arguments;
    if (isGenericAttr) {
      arguments =
          new[] { wireEnumArg0 }
              .Concat(
                  attributeData
                      .ConstructorArguments
                      .Select((a, i) => GetConstructorArgumentValue_(
                                  a,
                                  i,
                                  parameters[i].Name,
                                  constructorArgSyntaxes,
                                  parentType)))
              .Concat(
                  Enumerable.Repeat(Type.Missing,
                                    Math.Max(0,
                                             expectedParameterCount -
                                             (1 +
                                              attributeData.ConstructorArguments
                                                  .Length))))
              .ToArray();
    } else if (hasTypeofArg0) {
      arguments =
          new[] { wireEnumArg0 }
              .Concat(
                  attributeData
                      .ConstructorArguments
                      .Skip(1)
                      .Select((a, i) => GetConstructorArgumentValue_(
                                  a,
                                  i + 1,
                                  parameters[i + 1].Name,
                                  constructorArgSyntaxes,
                                  parentType)))
              .Concat(
                  Enumerable.Repeat(Type.Missing,
                                    Math.Max(0,
                                             expectedParameterCount -
                                             attributeData.ConstructorArguments
                                                 .Length)))
              .ToArray();
    } else {
      arguments =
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
    }

   var instance = Asserts.AsA<Attribute>(constructor.Invoke(
        BindingFlags.OptionalParamBinding |
        BindingFlags.InvokeMethod |
        BindingFlags.CreateInstance,
        null,
        arguments,
        CultureInfo.InvariantCulture));

   var namedArgSyntaxes =
       attributeSyntax?.ArgumentList?.Arguments
                       .Where(arg => arg.NameEquals != null)
                       .ToArray();
   foreach (var namedArg in attributeData.NamedArguments) {
     if (namedArg.Value.Kind == TypedConstantKind.Type) {
       continue;
     }

     var value = GetNamedArgumentValue_(
         namedArg.Key,
         namedArg.Value,
         namedArgSyntaxes,
         parentType);

     var property = attributeType.GetProperty(
         namedArg.Key,
         BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
     if (property != null && property.CanWrite && property.PropertyType != typeof(Type)) {
       property.SetValue(instance, value);
       continue;
     }

     var field = attributeType.GetField(
         namedArg.Key,
         BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
     field?.SetValue(instance, value);
   }

   return instance;
  }

  private static object? GetNamedArgumentValue_(
      string propertyName,
      TypedConstant argument,
      AttributeArgumentSyntax[]? namedArgSyntaxes,
      ISymbol parentType) {
    if (argument.Kind == TypedConstantKind.Array) {
      return ConvertArrayConstant_(argument);
    }

    if (argument.Value is not string stringValue) {
      return argument.Value;
    }

    var matchingArgSyntax = namedArgSyntaxes?.FirstOrDefault(
        arg => arg.NameEquals?.Name.Identifier.ValueText == propertyName);
    if (matchingArgSyntax?.Expression is InvocationExpressionSyntax {
            Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" }
        } invocation) {
      return NameofUtil.GetChainedAccessFromCallerArgumentExpression(
          parentType,
          invocation.ToString());
    }

    return stringValue;
  }

  private static object? GetConstructorArgumentValue_(
      TypedConstant argument,
      int index,
      string parameterName,
      AttributeArgumentSyntax[]? constructorArgSyntaxes,
      ISymbol parentType) {
    if (argument.Kind == TypedConstantKind.Array) {
      return ConvertArrayConstant_(argument);
    }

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

    if (matchingArgSyntax?.Expression is InvocationExpressionSyntax {
            Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" }
        } invocation) {
      return NameofUtil.GetChainedAccessFromCallerArgumentExpression(
          parentType,
          invocation.ToString());
    }

    return stringValue;
  }

  private static Array? ConvertArrayConstant_(TypedConstant constant) {
    if (constant.IsNull) {
      return null;
    }

    var elementTypeSymbol = (constant.Type as IArrayTypeSymbol)?.ElementType;
    var elementType = elementTypeSymbol?.SpecialType switch {
        SpecialType.System_Byte => typeof(byte),
        SpecialType.System_SByte => typeof(sbyte),
        SpecialType.System_Int16 => typeof(short),
        SpecialType.System_UInt16 => typeof(ushort),
        SpecialType.System_Int32 => typeof(int),
        SpecialType.System_UInt32 => typeof(uint),
        SpecialType.System_Int64 => typeof(long),
        SpecialType.System_UInt64 => typeof(ulong),
        SpecialType.System_Single => typeof(float),
        SpecialType.System_Double => typeof(double),
        SpecialType.System_Boolean => typeof(bool),
        SpecialType.System_Char => typeof(char),
        SpecialType.System_String => typeof(string),
        _ => typeof(object),
    };

    var result = Array.CreateInstance(elementType, constant.Values.Length);
    for (var i = 0; i < constant.Values.Length; ++i) {
      result.SetValue(constant.Values[i].Value, i);
    }
    return result;
  }
}