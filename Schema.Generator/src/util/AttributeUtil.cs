using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.util.asserts;


namespace schema.util;

public static class AttributeUtil {
  private readonly struct CachedConstructor_(
      ConstructorInfo constructor,
      ParameterInfo[] parameters) {
    public readonly ConstructorInfo Constructor = constructor;
    public readonly ParameterInfo[] Parameters = parameters;
  }

  private sealed class AttributeTypeMetadata_(Type attributeType) {
    public readonly CachedConstructor_[] Constructors = InitializeConstructors_(attributeType);
    private readonly Dictionary<string, PropertyInfo> properties_ =
        InitializeProperties_(attributeType);
    private readonly Dictionary<string, FieldInfo> fields_ =
        InitializeFields_(attributeType);

    private static CachedConstructor_[] InitializeConstructors_(Type type) {
      var raw = type.GetConstructors();
      var cached = new CachedConstructor_[raw.Length];
      for (var i = 0; i < raw.Length; ++i) {
        cached[i] = new CachedConstructor_(raw[i], raw[i].GetParameters());
      }
      return cached;
    }

    private static Dictionary<string, PropertyInfo> InitializeProperties_(Type type) {
      var props = type.GetProperties(
          BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
      var dict = new Dictionary<string, PropertyInfo>(
          props.Length,
          StringComparer.Ordinal);
      for (var i = 0; i < props.Length; ++i) {
        var p = props[i];
        if (!dict.ContainsKey(p.Name)) {
          dict[p.Name] = p;
        }
      }
      return dict;
    }

    private static Dictionary<string, FieldInfo> InitializeFields_(Type type) {
      var fields = type.GetFields(
          BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
      var dict = new Dictionary<string, FieldInfo>(
          fields.Length,
          StringComparer.Ordinal);
      for (var i = 0; i < fields.Length; ++i) {
        var f = fields[i];
        if (!dict.ContainsKey(f.Name)) {
          dict[f.Name] = f;
        }
      }
      return dict;
    }

    public PropertyInfo? GetProperty(string name)
      => this.properties_.TryGetValue(name, out var prop) ? prop : null;

    public FieldInfo? GetField(string name)
      => this.fields_.TryGetValue(name, out var field) ? field : null;
  }

  private static readonly ConcurrentDictionary<Type, AttributeTypeMetadata_> METADATA_CACHE_ =
      new();

  private static AttributeTypeMetadata_ GetMetadata_(Type attributeType)
    => METADATA_CACHE_.GetOrAdd(attributeType, static t => new AttributeTypeMetadata_(t));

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

    var metadata = GetMetadata_(attributeType);
    var ctors = metadata.Constructors;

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

    ConstructorInfo? constructor = null;
    ParameterInfo[]? ctorParams = null;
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
      var expectedTailParamOffset = isGenericAttr ? 0 : 1;
      var expectedTailCount = parameters.Length - expectedTailParamOffset;

      bool MatchesSignature_(ParameterInfo[] cParameters, Type expectedArg0Type) {
        if (cParameters.Length != 1 + expectedTailCount ||
            cParameters[0].ParameterType != expectedArg0Type) {
          return false;
        }

        for (var i = 0; i < expectedTailCount; ++i) {
          if (parameters[expectedTailParamOffset + i].Name !=
              cParameters[1 + i].Name) {
            return false;
          }
        }

        return true;
      }

      if (targetWireTypeSymbol?.SpecialType == SpecialType.System_String) {
        for (var i = 0; i < ctors.Length; ++i) {
          if (MatchesSignature_(ctors[i].Parameters, typeof(Type))) {
            constructor = ctors[i].Constructor;
            ctorParams = ctors[i].Parameters;
            wireEnumArg0 = typeof(string);
            break;
          }
        }
      }

      if (constructor == null) {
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

        for (var i = 0; i < ctors.Length; ++i) {
          if (MatchesSignature_(ctors[i].Parameters, targetEnumType)) {
            constructor = ctors[i].Constructor;
            ctorParams = ctors[i].Parameters;
            break;
          }
        }
      }
    } else {
      for (var i = 0; i < ctors.Length; ++i) {
        var cParameters = ctors[i].Parameters;
        if (cParameters.Length != parameters.Length) {
          continue;
        }

        var match = true;
        for (var j = 0; j < parameters.Length; ++j) {
          if (parameters[j].Name != cParameters[j].Name) {
            match = false;
            break;
          }
        }

        if (match) {
          constructor = ctors[i].Constructor;
          ctorParams = cParameters;
          break;
        }
      }
    }

    if (constructor == null || ctorParams == null) {
      return null;
    }

    AttributeSyntax? cachedSyntax = null;
    var syntaxLoaded = false;
    SeparatedSyntaxList<AttributeArgumentSyntax>? GetArgListSyntax_() {
      if (!syntaxLoaded) {
        syntaxLoaded = true;
        cachedSyntax =
            attributeData.ApplicationSyntaxReference?.GetSyntax() as AttributeSyntax;
      }
      return cachedSyntax?.ArgumentList?.Arguments;
    }

    var parentType = attachedSymbol is IMethodSymbol or IFieldSymbol or IPropertySymbol
        ? attachedSymbol.ContainingType
        : attachedSymbol;

    var expectedParameterCount = ctorParams.Length;
    var arguments = new object?[expectedParameterCount];
    var ctorArgs = attributeData.ConstructorArguments;
    if (isGenericAttr) {
      arguments[0] = wireEnumArg0;
      for (var i = 0; i < ctorArgs.Length; ++i) {
        arguments[1 + i] = GetConstructorArgumentValue_(
            ctorArgs[i],
            i,
            parameters[i].Name,
            GetArgListSyntax_,
            parentType);
      }
      for (var i = 1 + ctorArgs.Length; i < expectedParameterCount; ++i) {
        arguments[i] = Type.Missing;
      }
    } else if (hasTypeofArg0) {
      arguments[0] = wireEnumArg0;
      for (var i = 1; i < ctorArgs.Length; ++i) {
        arguments[i] = GetConstructorArgumentValue_(
            ctorArgs[i],
            i,
            parameters[i].Name,
            GetArgListSyntax_,
            parentType);
      }
      for (var i = ctorArgs.Length; i < expectedParameterCount; ++i) {
        arguments[i] = Type.Missing;
      }
    } else {
      for (var i = 0; i < ctorArgs.Length; ++i) {
        arguments[i] = GetConstructorArgumentValue_(
            ctorArgs[i],
            i,
            parameters[i].Name,
            GetArgListSyntax_,
            parentType);
      }
      for (var i = ctorArgs.Length; i < expectedParameterCount; ++i) {
        arguments[i] = Type.Missing;
      }
    }

    var instance = Asserts.AsA<Attribute>(constructor.Invoke(
        BindingFlags.OptionalParamBinding |
        BindingFlags.InvokeMethod |
        BindingFlags.CreateInstance,
        null,
        arguments,
        CultureInfo.InvariantCulture));

    var namedArgs = attributeData.NamedArguments;
    for (var i = 0; i < namedArgs.Length; ++i) {
      var namedArg = namedArgs[i];
      if (namedArg.Value.Kind is TypedConstantKind.Type or TypedConstantKind.Error) {
        continue;
      }

      var value = GetNamedArgumentValue_(
          namedArg.Key,
          namedArg.Value,
          GetArgListSyntax_,
          parentType);

      var property = metadata.GetProperty(namedArg.Key);
      if (property != null && property.CanWrite && property.PropertyType != typeof(Type)) {
        if (CanAssignNamedArgument_(property.PropertyType, value)) {
          property.SetValue(instance, value);
        }
        continue;
      }

      var field = metadata.GetField(namedArg.Key);
      if (field != null && CanAssignNamedArgument_(field.FieldType, value)) {
        field.SetValue(instance, value);
      }
    }

    return instance;
  }

  private static bool CanAssignNamedArgument_(Type targetType, object? value) {
    if (value == null) {
      return !targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null;
    }

    var nonNullTarget = Nullable.GetUnderlyingType(targetType) ?? targetType;
    if (nonNullTarget.IsEnum) {
      return nonNullTarget.IsInstanceOfType(value) ||
             Enum.GetUnderlyingType(nonNullTarget) == value.GetType();
    }
    return nonNullTarget.IsInstanceOfType(value);
  }

  /// <summary>
  /// Extracts a positional string argument from an attribute, resolving
  /// <c>nameof(...)</c> chains against <paramref name="parentType"/>.
  /// </summary>
  internal static string? GetFirstStringMemberPathArgument(
      AttributeData attrData,
      ISymbol parentType)
    => GetStringMemberPathArgument(attrData, 0, parentType);

  /// <summary>
  /// Extracts the string argument at <paramref name="argIndex"/> from an attribute,
  /// resolving <c>nameof(...)</c> chains against <paramref name="parentType"/>.
  /// </summary>
  internal static string? GetStringMemberPathArgument(
      AttributeData attrData,
      int argIndex,
      ISymbol parentType) {
    if ((uint) argIndex >= (uint) attrData.ConstructorArguments.Length ||
        attrData.ConstructorArguments[argIndex].Value is not string) {
      return null;
    }

    var paramName =
        attrData.AttributeConstructor is { Parameters: var ctorParams } &&
        (uint) argIndex < (uint) ctorParams.Length
            ? ctorParams[argIndex].Name
            : "";
    return GetConstructorArgumentValue_(
        attrData.ConstructorArguments[argIndex],
        argIndex,
        paramName,
        () => (attrData.ApplicationSyntaxReference?.GetSyntax() as AttributeSyntax)
            ?.ArgumentList?.Arguments,
        parentType) as string;
  }

  /// <summary>
  /// Extracts a named string argument from an attribute, resolving
  /// <c>nameof(...)</c> chains against <paramref name="parentType"/>.
  /// </summary>
  internal static string? GetNamedStringMemberPathArgument(
      AttributeData attrData,
      string namedArgName,
      ISymbol parentType) {
    foreach (var namedArg in attrData.NamedArguments) {
      if (namedArg.Key == namedArgName &&
          namedArg.Value.Value is string) {
        return GetNamedArgumentValue_(
            namedArgName,
            namedArg.Value,
            () => (attrData.ApplicationSyntaxReference?.GetSyntax() as AttributeSyntax)
                ?.ArgumentList?.Arguments,
            parentType) as string;
      }
    }

    return null;
  }

  private static object? GetNamedArgumentValue_(
      string propertyName,
      TypedConstant argument,
      Func<SeparatedSyntaxList<AttributeArgumentSyntax>?> getArgListSyntax,
      ISymbol parentType) {
    if (argument.Kind == TypedConstantKind.Array) {
      return ConvertArrayConstant_(argument);
    }

    if (argument.Value is not string stringValue) {
      return argument.Value;
    }

    var argsSyntax = getArgListSyntax();
    if (argsSyntax is { Count: > 0 } argList) {
      foreach (var arg in argList) {
        if (arg.NameEquals?.Name.Identifier.ValueText == propertyName) {
          if (arg.Expression is InvocationExpressionSyntax {
                  Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" }
              } invocation) {
            return NameofUtil.GetChainedAccessFromCallerArgumentExpression(
                parentType,
                invocation.ToString());
          }
          break;
        }
      }
    }

    return stringValue;
  }

  private static object? GetConstructorArgumentValue_(
      TypedConstant argument,
      int index,
      string parameterName,
      Func<SeparatedSyntaxList<AttributeArgumentSyntax>?> getArgListSyntax,
      ISymbol parentType) {
    if (argument.Kind == TypedConstantKind.Array) {
      return ConvertArrayConstant_(argument);
    }

    if (argument.Value is not string stringValue) {
      return argument.Value;
    }

    var argsSyntax = getArgListSyntax();
    if (argsSyntax is { Count: > 0 } argList) {
      AttributeArgumentSyntax? matchingArgSyntax = null;
      var positionalIdx = 0;
      foreach (var arg in argList) {
        if (arg.NameEquals != null) {
          continue;
        }

        if (arg.NameColon?.Name.Identifier.ValueText == parameterName) {
          matchingArgSyntax = arg;
          break;
        }

        if (positionalIdx == index && arg.NameColon == null) {
          matchingArgSyntax = arg;
        }
        positionalIdx++;
      }

      if (matchingArgSyntax?.Expression is InvocationExpressionSyntax {
              Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" }
          } invocation) {
        return NameofUtil.GetChainedAccessFromCallerArgumentExpression(
            parentType,
            invocation.ToString());
      }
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