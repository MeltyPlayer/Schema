using schema.binary.parser;
using schema.util.symbols;

using Microsoft.CodeAnalysis;


namespace schema.binary.attributes;

/// <summary>
///   Generator-side reference to a member of a schema container, resolved
///   from a member name passed into a schema attribute.
/// </summary>
public interface IMemberReference {
  string Name { get; }
  ITypeInfo ContainerTypeInfo { get; }
  IBetterSymbol MemberSymbol { get; }
  ITypeSymbol MemberTypeSymbol { get; }
  ITypeInfo MemberTypeInfo { get; }

  bool IsInteger { get; }
  bool IsFloat { get; }
  bool IsBool { get; }
  bool IsSequence { get; }
  bool IsString { get; }
}

public interface IMemberReference<T> : IMemberReference { }

public class MemberReference(
    string name,
    ITypeInfo containerTypeInfo,
    IBetterSymbol memberSymbol,
    ITypeSymbol memberTypeSymbol,
    ITypeInfo memberTypeInfo)
    : IMemberReference {
  public string Name { get; } = name;
  public ITypeInfo ContainerTypeInfo { get; } = containerTypeInfo;
  public IBetterSymbol MemberSymbol { get; } = memberSymbol;
  public ITypeSymbol MemberTypeSymbol { get; } = memberTypeSymbol;
  public ITypeInfo MemberTypeInfo { get; } = memberTypeInfo;

  public bool IsInteger => this.MemberTypeInfo is IIntegerTypeInfo;

  public bool IsFloat
    => this.MemberTypeInfo is INumberTypeInfo {
        NumberType: (SchemaNumberType.HALF
                     or SchemaNumberType.SINGLE
                     or SchemaNumberType.DOUBLE
                     or SchemaNumberType.SN8
                     or SchemaNumberType.SN16
                     or SchemaNumberType.UN8
                     or SchemaNumberType.UN16)
    };

  public bool IsBool => this.MemberTypeInfo is IBoolTypeInfo;

  public bool IsSequence => this.MemberTypeInfo is ISequenceTypeInfo;

  public bool IsString => this.MemberTypeInfo is IStringTypeInfo;
}

public class MemberReference<T>(
    string name,
    ITypeInfo containerTypeInfo,
    IBetterSymbol memberSymbol,
    ITypeSymbol memberTypeSymbol,
    ITypeInfo memberTypeInfo)
    : MemberReference(name,
                      containerTypeInfo,
                      memberSymbol,
                      memberTypeSymbol,
                      memberTypeInfo),
      IMemberReference<T>;

