using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.util.asserts;
using schema.util.symbols;


namespace schema.binary.parser;

public enum SchemaTypeKind {
  BOOL,
  INTEGER,
  FLOAT,
  CHAR,
  STRING,
  ENUM,
  CONTAINER,
  GENERIC,
  SEQUENCE,
  TUPLE,
}

public interface ITypeInfo {
  ITypeSymbol TypeSymbol { get; }
  SchemaTypeKind Kind { get; }
  bool IsReadOnly { get; }
  bool IsNullable { get; }
}

public interface ITupleElementTypeInfo {
  string Name { get; }
  ITypeSymbol TypeSymbol { get; }
  ITypeInfo? TypeInfo { get; }
}

public interface ITupleTypeInfo : ITypeInfo {
  ITupleElementTypeInfo[] Elements { get; }
}

public interface IPrimitiveTypeInfo : ITypeInfo {
  SchemaPrimitiveType PrimitiveType { get; }
}

public interface IBoolTypeInfo : IPrimitiveTypeInfo { }

public interface INumberTypeInfo : IPrimitiveTypeInfo {
  NumberType NumberType { get; }
}

public interface IIntegerTypeInfo : INumberTypeInfo {
  IntegerType IntegerType { get; }
}

public interface IEnumTypeInfo : IPrimitiveTypeInfo { }

public interface ICharTypeInfo : IPrimitiveTypeInfo { }

public interface IStringTypeInfo : ITypeInfo { }

public interface IContainerTypeInfo : ITypeInfo { }

public interface IGenericTypeInfo : ITypeInfo {
  ITypeInfo[] ConstraintTypeInfos { get; }
}

public interface ISequenceTypeInfo : ITypeInfo {
  SequenceType SequenceType { get; }
  bool IsLengthConst { get; }
  ITypeInfo ElementTypeInfo { get; }

  int ArrayRank { get; }
  string LengthName { get; }
}

public class TypeInfoParser {
  public static TypeInfoParser Instance { get; } = new();

  public enum ParseStatus {
    SUCCESS,
    NOT_A_FIELD_OR_PROPERTY_OR_METHOD,
    NOT_IMPLEMENTED,
  }

  public IEnumerable<(ParseStatus, ISymbol, ITypeSymbol, ITypeInfo?)>
      ParseMembers(
          INamedTypeSymbol containerSymbol,
          bool treatInitOnlyAsWritable = false,
          HashSet<string>? ctorCandidateMemberNames = null) {
    foreach (var memberSymbol in containerSymbol.GetInstanceMembers()) {
      // Tries to parse the type to get info about it
      var parseStatus = this.ParseMember(
          memberSymbol,
          out var memberTypeSymbol,
          out var memberTypeInfo,
          treatInitOnlyAsWritable,
          ctorCandidateMemberNames);
      yield return (parseStatus, memberSymbol, memberTypeSymbol,
                    memberTypeInfo);
    }
  }

  public ParseStatus ParseMember(ISymbol memberSymbol,
                                 out ITypeSymbol? memberTypeSymbol,
                                 out ITypeInfo? memberTypeInfo,
                                 bool treatInitOnlyAsWritable = false,
                                 HashSet<string>? ctorCandidateMemberNames = null) {
    memberTypeSymbol = null;
    memberTypeInfo = null;

    if (memberSymbol is IMethodSymbol) {
      return ParseStatus.SUCCESS;
    }

    if (!GetTypeOfMember_(
            memberSymbol,
            out memberTypeSymbol,
            out var isReadonly,
            treatInitOnlyAsWritable,
            ctorCandidateMemberNames)) {
      return ParseStatus.NOT_A_FIELD_OR_PROPERTY_OR_METHOD;
    }

    var memberName = memberSymbol.Name;

    // Primary constructor params.
    if (memberName.Contains('<') || memberName.Contains('>')) {
      return ParseStatus.NOT_A_FIELD_OR_PROPERTY_OR_METHOD;
    }

    // Record equality contract.
    if (memberSymbol.ContainingType.IsRecord &&
        memberSymbol.Name == "EqualityContract") {
      return ParseStatus.NOT_A_FIELD_OR_PROPERTY_OR_METHOD;
    }

    return this.ParseTypeSymbol(
        memberTypeSymbol,
        isReadonly,
        out memberTypeInfo);
  }

  public ParseStatus ParseTypeSymbol(
      ITypeSymbol typeSymbol,
      bool isReadonly,
      out ITypeInfo typeInfo) {
    this.ParseNullable_(ref typeSymbol, out var isNullable);

    if (typeSymbol.IsPrimitive(out var primitiveType)) {
      switch (primitiveType) {
        case SchemaPrimitiveType.Boolean: {
          typeInfo = new BoolTypeInfo(
              typeSymbol,
              isReadonly,
              isNullable);
          return ParseStatus.SUCCESS;
        }
        case SchemaPrimitiveType.Byte:
        case SchemaPrimitiveType.SByte:
        case SchemaPrimitiveType.Int16:
        case SchemaPrimitiveType.UInt16:
        case SchemaPrimitiveType.Int32:
        case SchemaPrimitiveType.UInt32:
        case SchemaPrimitiveType.Int64:
        case SchemaPrimitiveType.UInt64: {
          typeInfo = new IntegerTypeInfo(
              typeSymbol,
              SchemaTypeKind.INTEGER,
              primitiveType.AsIntegerType(),
              isReadonly,
              isNullable);
          return ParseStatus.SUCCESS;
        }
        case SchemaPrimitiveType.Int128:
        case SchemaPrimitiveType.UInt128: {
          typeInfo = new SpecialIntegerTypeInfo(
              typeSymbol,
              primitiveType,
              isReadonly,
              isNullable);
          return ParseStatus.SUCCESS;
        }
        case SchemaPrimitiveType.SNorm8:
        case SchemaPrimitiveType.UNorm8:
        case SchemaPrimitiveType.SNorm16:
        case SchemaPrimitiveType.UNorm16:
        case SchemaPrimitiveType.SystemHalf:
        case SchemaPrimitiveType.Single:
        case SchemaPrimitiveType.Double:
        case SchemaPrimitiveType.Decimal: {
          typeInfo = new FloatTypeInfo(
              typeSymbol,
              SchemaTypeKind.FLOAT,
              primitiveType,
              isReadonly,
              isNullable);
          return ParseStatus.SUCCESS;
        }
        case SchemaPrimitiveType.Char: {
          typeInfo = new CharTypeInfo(
              typeSymbol,
              isReadonly,
              isNullable);
          return ParseStatus.SUCCESS;
        }
        case SchemaPrimitiveType.Enum: {
          typeInfo = new EnumTypeInfo(
              typeSymbol,
              isReadonly,
              isNullable);
          return ParseStatus.SUCCESS;
        }
        default: throw new ArgumentOutOfRangeException();
      }
    }

    if (typeSymbol.IsString()) {
      typeInfo = new StringTypeInfo(
          typeSymbol,
          isReadonly,
          isNullable);
      return ParseStatus.SUCCESS;
    }

    if (typeSymbol.IsSequence(out var elementTypeV2, out var sequenceType)) {
      var elementParseStatus = this.ParseTypeSymbol(
          elementTypeV2,
          sequenceType.IsReadOnly(),
          out var elementTypeInfo);
      if (elementParseStatus != ParseStatus.SUCCESS) {
        typeInfo = default;
        return elementParseStatus;
      }

      var arrayRank = (typeSymbol as IArrayTypeSymbol)?.Rank ?? 1;
      typeInfo = new SequenceTypeInfo(
          typeSymbol,
          isReadonly,
          isNullable,
          sequenceType,
          isReadonly && sequenceType.IsConstLength(),
          elementTypeInfo,
          arrayRank);
      return ParseStatus.SUCCESS;
    }

    if (typeSymbol.IsTuple(out var tupleElements)) {
      var parsedElements = new List<ITupleElementTypeInfo>();
      foreach (var elem in tupleElements) {
        var elemParseStatus = this.ParseTypeSymbol(
            elem.Type,
            isReadonly,
            out var elemTypeInfo);
        parsedElements.Add(new TupleElementTypeInfo(
            elem.Name,
            elem.Type,
            elemParseStatus == ParseStatus.SUCCESS ? elemTypeInfo : null));
      }

      typeInfo = new TupleTypeInfo(
          typeSymbol,
          isReadonly,
          isNullable,
          parsedElements.ToArray());
      return ParseStatus.SUCCESS;
    }

    if (typeSymbol.IsClass() ||
        typeSymbol.IsInterface() ||
        typeSymbol.IsStruct() ||
        typeSymbol is IErrorTypeSymbol) {
      typeInfo = new ContainerTypeInfo(
          typeSymbol,
          isReadonly,
          isNullable);
      return ParseStatus.SUCCESS;
    }

    if (typeSymbol.IsGenericTypeParameter(out var typeParameterSymbol)) {
      var constraintTypeInfos =
          typeParameterSymbol
              .ConstraintTypes
              .Where(t => t is not IErrorTypeSymbol)
              .Select(constraintType => {
                        var parseStatus = this.ParseTypeSymbol(
                            constraintType,
                            isReadonly,
                            out var constraintTypeInfo);

                        if (parseStatus != ParseStatus.SUCCESS) {
                          Asserts.Fail($"Expected {parseStatus} to equal {ParseStatus.SUCCESS}.");
                        }

                        return constraintTypeInfo;
                      })
              .ToArray();

      typeInfo = new GenericTypeInfo(
          constraintTypeInfos,
          typeSymbol,
          isReadonly,
          isNullable);
      return ParseStatus.SUCCESS;
    }

    typeInfo = default;
    return ParseStatus.NOT_IMPLEMENTED;
  }

  public ITypeInfo AssertParseType(ITypeSymbol typeSymbol) {
    var parseStatus
        = this.ParseTypeSymbol(typeSymbol, true, out var typeInfo);
    if (parseStatus != ParseStatus.SUCCESS) {
      throw new NotImplementedException();
    }

    return typeInfo;
  }

  private bool GetTypeOfMember_(
      ISymbol memberSymbol,
      out ITypeSymbol memberTypeSymbol,
      out bool isMemberReadonly,
      bool treatInitOnlyAsWritable = false,
      HashSet<string>? ctorCandidateMemberNames = null) {
    var inCtor = ctorCandidateMemberNames?.Contains(memberSymbol.Name) == true;
    switch (memberSymbol) {
      case IPropertySymbol propertySymbol: {
        isMemberReadonly = propertySymbol.SetMethod switch {
            null => !inCtor,
            { IsInitOnly: true } => !treatInitOnlyAsWritable && !inCtor,
            _ => false,
        };
        memberTypeSymbol = propertySymbol.Type;
        return true;
      }
      case IFieldSymbol fieldSymbol: {
        isMemberReadonly = fieldSymbol.IsReadOnly && !inCtor;
        memberTypeSymbol = fieldSymbol.Type;
        return true;
      }
      default: {
        isMemberReadonly = false;
        memberTypeSymbol = default;
        return false;
      }
    }
  }

  private void ParseNullable_(ref ITypeSymbol typeSymbol,
                              out bool isNullable) {
    isNullable = false;
    if (typeSymbol.IsType(typeof(Nullable<>))) {
      Asserts.True(typeSymbol.IsGeneric(out _, out var genericArguments));
      typeSymbol = genericArguments[0];
      isNullable = true;
    } else if (typeSymbol.IsNullable(out _)) {
      isNullable = true;
    }
  }

  private record BoolTypeInfo(
      ITypeSymbol TypeSymbol,
      bool IsReadOnly,
      bool IsNullable) : IBoolTypeInfo {
    public ITypeSymbol TypeSymbol { get; } = TypeSymbol;

    public SchemaPrimitiveType PrimitiveType => SchemaPrimitiveType.Boolean;
    public SchemaTypeKind Kind => SchemaTypeKind.BOOL;

    public bool IsReadOnly { get; } = IsReadOnly;
    public bool IsNullable { get; } = IsNullable;
  }


  private class FloatTypeInfo(
      ITypeSymbol typeSymbol,
      SchemaTypeKind kind,
      SchemaPrimitiveType primitiveType,
      bool isReadonly,
      bool isNullable)
      : INumberTypeInfo {
    public ITypeSymbol TypeSymbol { get; } = typeSymbol;
    public SchemaTypeKind Kind { get; } = kind;
    public SchemaPrimitiveType PrimitiveType { get; } = primitiveType;
    public NumberType NumberType => this.PrimitiveType.AsNumberType();

    public bool IsReadOnly { get; } = isReadonly;
    public bool IsNullable { get; } = isNullable;
  }

  private record SpecialIntegerTypeInfo(
      ITypeSymbol TypeSymbol,
      SchemaPrimitiveType PrimitiveType,
      bool IsReadOnly,
      bool IsNullable) : IIntegerTypeInfo {
    public SchemaTypeKind Kind => SchemaTypeKind.INTEGER;
    public IntegerType IntegerType => IntegerType.Undefined;
    public NumberType NumberType => NumberType.Undefined;
  }

  private record IntegerTypeInfo(
      ITypeSymbol TypeSymbol,
      SchemaTypeKind Kind,
      IntegerType IntegerType,
      bool IsReadOnly,
      bool IsNullable) : IIntegerTypeInfo {
    public ITypeSymbol TypeSymbol { get; } = TypeSymbol;
    public SchemaTypeKind Kind { get; } = Kind;
    public IntegerType IntegerType { get; } = IntegerType;

    public NumberType NumberType => this.IntegerType.AsNumberType();

    public SchemaPrimitiveType PrimitiveType
      => this.NumberType.AsPrimitiveType();

    public bool IsReadOnly { get; } = IsReadOnly;
    public bool IsNullable { get; } = IsNullable;
  }

  private record CharTypeInfo(
      ITypeSymbol TypeSymbol,
      bool IsReadOnly,
      bool IsNullable) : ICharTypeInfo {
    public SchemaPrimitiveType PrimitiveType => SchemaPrimitiveType.Char;
    public SchemaTypeKind Kind => SchemaTypeKind.CHAR;

    public ITypeSymbol TypeSymbol { get; } = TypeSymbol;

    public bool IsReadOnly { get; } = IsReadOnly;
    public bool IsNullable { get; } = IsNullable;
  }

  private record StringTypeInfo(
      ITypeSymbol TypeSymbol,
      bool IsReadOnly,
      bool IsNullable) : IStringTypeInfo {
    public SchemaTypeKind Kind => SchemaTypeKind.STRING;

    public ITypeSymbol TypeSymbol { get; } = TypeSymbol;

    public bool IsReadOnly { get; } = IsReadOnly;
    public bool IsNullable { get; } = IsNullable;
  }

  private class EnumTypeInfo(
      ITypeSymbol typeSymbol,
      bool isReadonly,
      bool isNullable)
      : IEnumTypeInfo {
    public SchemaPrimitiveType PrimitiveType => SchemaPrimitiveType.Enum;
    public SchemaTypeKind Kind => SchemaTypeKind.ENUM;

    public ITypeSymbol TypeSymbol { get; } = typeSymbol;

    public bool IsReadOnly { get; } = isReadonly;
    public bool IsNullable { get; } = isNullable;
  }

  private class ContainerTypeInfo(
      ITypeSymbol typeSymbol,
      bool isReadonly,
      bool isNullable)
      : IContainerTypeInfo {
    public SchemaTypeKind Kind => SchemaTypeKind.CONTAINER;

    public ITypeSymbol TypeSymbol { get; } = typeSymbol;

    public bool IsReadOnly { get; } = isReadonly;
    public bool IsNullable { get; } = isNullable;
  }

  private class GenericTypeInfo(
      ITypeInfo[] constraintTypeInfos,
      ITypeSymbol typeSymbol,
      bool isReadonly,
      bool isNullable)
      : IGenericTypeInfo {
    public SchemaTypeKind Kind => SchemaTypeKind.GENERIC;

    public ITypeInfo[] ConstraintTypeInfos { get; } = constraintTypeInfos;
    public ITypeSymbol TypeSymbol { get; } = typeSymbol;

    public bool IsReadOnly { get; } = isReadonly;
    public bool IsNullable { get; } = isNullable;
  }

  private class SequenceTypeInfo(
      ITypeSymbol typeSymbol,
      bool isReadonly,
      bool isNullable,
      SequenceType sequenceType,
      bool isLengthConst,
      ITypeInfo containedType,
      int arrayRank = 1) : ISequenceTypeInfo {
    public SchemaTypeKind Kind => SchemaTypeKind.SEQUENCE;

    public ITypeSymbol TypeSymbol { get; } = typeSymbol;

    public bool IsReadOnly { get; } = isReadonly;
    public bool IsNullable { get; } = isNullable;

    public SequenceType SequenceType { get; } = sequenceType;
    public bool IsLengthConst { get; } = isLengthConst;
    public ITypeInfo ElementTypeInfo { get; } = containedType;
    public int ArrayRank { get; } = arrayRank;

    public string LengthName
      => this.SequenceType is SequenceType.MUTABLE_ARRAY
                              or SequenceType.MULTI_DIM_ARRAY
                              or SequenceType.IMMUTABLE_ARRAY
                              or SequenceType.MEMORY
                              or SequenceType.READ_ONLY_MEMORY
          ? "Length"
          : "Count";
  }

  private sealed record TupleElementTypeInfo(
      string Name,
      ITypeSymbol TypeSymbol,
      ITypeInfo? TypeInfo) : ITupleElementTypeInfo;

  private sealed class TupleTypeInfo(
      ITypeSymbol typeSymbol,
      bool isReadonly,
      bool isNullable,
      ITupleElementTypeInfo[] elements) : ITupleTypeInfo {
    public SchemaTypeKind Kind => SchemaTypeKind.TUPLE;
    public ITypeSymbol TypeSymbol { get; } = typeSymbol;
    public bool IsReadOnly { get; } = isReadonly;
    public bool IsNullable { get; } = isNullable;
    public ITupleElementTypeInfo[] Elements { get; } = elements;
  }
}