using schema.binary.attributes;
using schema.util.asserts;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.codegen.emitters;

internal sealed class SequenceTarget {
  public SequenceTarget(
      ISchemaValueMember member,
      string? targetAccessor = null,
      string? arrayLengthExpr = null,
      string selfAccessor = "this",
      bool trackElementPositions = false,
      string? elementIndexExpr = null,
      int nestDepth = 0) {
    this.Member = member;
    this.SequenceTypeInfo =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    this.EscapedMemberName = member.Name.EscapeKeyword();
    this.SelfAccessor = selfAccessor;
    this.MemberAccessor = selfAccessor is "_m_" or "_soa_"
        ? CodegenFormatting.FormatMemberAccess(member.Name, selfAccessor)
        : $"{selfAccessor}.{this.EscapedMemberName}";
    this.Target = targetAccessor ?? this.MemberAccessor;
    this.HasExplicitTarget = targetAccessor != null;
    this.LengthExpr =
        arrayLengthExpr ??
        $"{this.Target}.{this.SequenceTypeInfo.LengthName}";
    this.TrackElementPositions = trackElementPositions;
    this.ElementIndexExpr = elementIndexExpr;
    this.NestDepth = nestDepth;
    this.ElementType = this.SequenceTypeInfo.ElementType;
    if (this.ElementType is IGenericMemberType genericElementType) {
      this.ElementType = genericElementType.ConstraintType;
    }
  }

  public ISchemaValueMember Member { get; }
  public ISequenceMemberType SequenceTypeInfo { get; }
  public SequenceType Kind => this.SequenceTypeInfo.SequenceType;
  public string EscapedMemberName { get; }
  public string SelfAccessor { get; }
  public string MemberAccessor { get; }
  public string Target { get; }
  public bool HasExplicitTarget { get; }
  public string LengthExpr { get; }
  public bool TrackElementPositions { get; }
  public string? ElementIndexExpr { get; }
  public int NestDepth { get; }
  public IMemberType? ElementType { get; }

  public string FormatSelfPath(string rawPath)
    => this.SelfAccessor is "_m_" or "_soa_"
        ? CodegenFormatting.FormatMemberAccess(rawPath, this.SelfAccessor)
        : $"{this.SelfAccessor}.{CodegenFormatting.FormatEscapedMemberPath(rawPath)}";

  public bool IsSpanMemory
    => this.Kind is SequenceType.MEMORY or SequenceType.READ_ONLY_MEMORY;

  public bool NeedsTempArrayOnFixedRead
    => (this.Kind is SequenceType.IMMUTABLE_ARRAY
                  or SequenceType.READ_ONLY_MEMORY ||
        ((this.SequenceTypeInfo.PointersToElements != null ||
          this.Member.Offset is { OffsetMemberIsSequence: true }) &&
         this.Kind == SequenceType.MEMORY &&
         !this.SequenceTypeInfo.IsLengthConst)) &&
       this.SequenceTypeInfo.LengthSourceType != SequenceCountType.ReadOnly;

  public bool NeedsSpanSafeDeferredPointerAssign
    => !this.HasExplicitTarget &&
       this.Kind == SequenceType.MEMORY &&
       this.SequenceTypeInfo.IsLengthConst;

  public string ReadIndexTarget
    => !this.HasExplicitTarget && this.Kind == SequenceType.MEMORY
        ? $"{this.Target}.Span"
        : this.Target;

  public bool CanRefIndexElement
    => this.ElementType is { IsNullable: false } &&
       (this.HasExplicitTarget ||
        this.Kind is SequenceType.MUTABLE_ARRAY
                  or SequenceType.MEMORY
                  or SequenceType.MULTI_DIM_ARRAY);

  public string WriteEnumerableExpr
    => this.IsSpanMemory ? $"{this.Target}.Span" : this.Target;

  public string WriteIndexExpr(string indexVar)
    => $"{this.WriteEnumerableExpr}[{indexVar}]";

  public void EmitInitializeNullableIfNeeded(ISourceWriter sw) {
    if (this.SequenceTypeInfo is {
            IsNullable: true,
            SequenceType: not (SequenceType.MUTABLE_ARRAY or SequenceType.IMMUTABLE_ARRAY)
        }) {
      sw.WriteLine(
          $"{this.Target} = new {this.SequenceTypeInfo.NonNullableQualifiedName}();");
    }
  }

  public void EmitEmpty(ISourceWriter sw) {
    if (this.Kind == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine(
          $"{this.Target} = System.Collections.Immutable.ImmutableArray<{this.SequenceTypeInfo.ElementQualifiedName}>.Empty;");
    } else if (this.Kind == SequenceType.READ_ONLY_MEMORY) {
      sw.WriteLine(
          $"{this.Target} = ReadOnlyMemory<{this.SequenceTypeInfo.ElementQualifiedName}>.Empty;");
    } else {
      SequenceCodegen.EmitResizeArray(
          sw,
          this.Member,
          "0",
          this.HasExplicitTarget || this.SelfAccessor != "this"
              ? this.Target
              : null);
    }
  }

  public void EmitCommitFromArray(ISourceWriter sw, string arrayVar) {
    if (this.Kind == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine(
          $"{this.Target} = SequencesUtil.MoveToImmutableArray({arrayVar});");
    } else {
      sw.WriteLine($"{this.Target} = {arrayVar};");
    }
  }

  public void EmitCommitFromList(ISourceWriter sw, string listVar) {
    if (this.Kind is SequenceType.MUTABLE_ARRAY
                     or SequenceType.MEMORY
                     or SequenceType.READ_ONLY_MEMORY) {
      sw.WriteLine($"{this.Target} = {listVar}.ToArray();");
    } else if (this.Kind == SequenceType.IMMUTABLE_ARRAY) {
      sw.WriteLine(
          $"{this.Target} = System.Collections.Immutable.ImmutableArray.CreateRange({listVar});");
    }
  }

  public static string GetRowSpanAccess(
      ISequenceMemberType innerSeq,
      string rowExpr)
    => innerSeq.SequenceType is SequenceType.MEMORY or SequenceType.READ_ONLY_MEMORY
        ? $"{rowExpr}.Span"
        : rowExpr;
}

