using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.symbols;


namespace schema.binary.attributes;

/// <summary>
///   Lazily binds and caches schema attributes for a single non-skipped member
///   within its container, deferring symbol resolution until after ignored
///   members are skipped.
/// </summary>
public sealed class BoundMemberAttributes {
  private readonly IBetterSymbol<INamedTypeSymbol> containerSymbol_;
  private readonly IBetterSymbol memberSymbol_;
  private MemberReferenceResolver? resolver_;

  internal BoundMemberAttributes(
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      IBetterSymbol memberSymbol) {
    this.containerSymbol_ = containerSymbol;
    this.memberSymbol_ = memberSymbol;
  }

  private bool hasAlignStart_;
  private BoundAlignStart? alignStart_;
  private bool hasAlignEnd_;
  private AlignEndModel? alignEnd_;
  private bool hasElementAlignStart_;
  private AlignEndModel? elementAlignStart_;
  private bool hasElementAlignEnd_;
  private AlignEndModel? elementAlignEnd_;

  private bool hasIf_;
  private IIfAttribute? ifAttribute_;
  private IfValidationStatus ifValidationStatus_;
  private string? ifOffendingAttrName_;

  private bool hasPointerTo_;
  private IPointerToAttribute? pointerTo_;

  private bool hasScopedSize_;
  private IScopedSizeAttribute? scopedSize_;

  private bool hasSizeOfMember_;
  private BoundSizeOfMember? sizeOfMember_;

  private bool hasSequenceLength_;
  private ISequenceLengthAttribute? sequenceLength_;

  private IReadOnlyList<BoundLengthOfSequence>? lengthOfSequences_;

  private bool hasStringLength_;
  private IStringLengthAttribute? stringLength_;

  private IReadOnlyList<BoundLengthOfString>? lengthOfStrings_;

  private IReadOnlyList<IMemberReference>? hasValues_;

  private MemberReferenceResolver Resolver
    => this.resolver_ ??= new MemberReferenceResolver(
        this.memberSymbol_,
        this.containerSymbol_,
        this.memberSymbol_.Name);

  public BoundAlignStart? GetAlignStart() {
    if (this.hasAlignStart_) {
      return this.alignStart_;
    }

    this.hasAlignStart_ = true;
    var attr = this.memberSymbol_.GetAttribute<AlignStartAttribute>();
    if (attr == null) {
      return null;
    }

    IMemberReference? otherMember = null;
    if (attr.OtherMemberName != null &&
        !this.Resolver.TryGetOtherMemberRelativeToContainer(
            attr.OtherMemberName,
            out otherMember)) {
      return null;
    }

    return this.alignStart_ = new BoundAlignStart(
        attr.Method,
        attr.ConstAlign,
        otherMember,
        attr.FillByte);
  }

  public AlignEndModel? GetAlignEnd() {
    if (this.hasAlignEnd_) {
      return this.alignEnd_;
    }

    this.hasAlignEnd_ = true;
    var attr = this.memberSymbol_.GetAttribute<AlignEndAttribute>();
    if (attr == null) {
      return null;
    }

    return this.alignEnd_ = this.BindAlignment_(
        attr.Method,
        attr.ConstAlign,
        attr.OtherMemberName,
        attr.FillByte,
        allowSelfMember: true);
  }

  public AlignEndModel? GetElementAlignStart() {
    if (this.hasElementAlignStart_) {
      return this.elementAlignStart_;
    }

    this.hasElementAlignStart_ = true;
    var attr = this.memberSymbol_.GetAttribute<ElementAlignStartAttribute>();
    if (attr == null) {
      return null;
    }

    return this.elementAlignStart_ = this.BindAlignment_(
        attr.Method,
        attr.ConstAlign,
        attr.OtherMemberName,
        attr.FillByte);
  }

  public AlignEndModel? GetElementAlignEnd() {
    if (this.hasElementAlignEnd_) {
      return this.elementAlignEnd_;
    }

    this.hasElementAlignEnd_ = true;
    var attr = this.memberSymbol_.GetAttribute<ElementAlignEndAttribute>();
    if (attr == null) {
      return null;
    }

    return this.elementAlignEnd_ = this.BindAlignment_(
        attr.Method,
        attr.ConstAlign,
        attr.OtherMemberName,
        attr.FillByte);
  }

  private AlignEndModel? BindAlignment_(
      AlignSourceType method,
      uint constAlign,
      string? otherMemberName,
      byte fillByte,
      bool allowSelfMember = false) {
    IMemberReference? otherMember = null;
    if (otherMemberName != null) {
      var assertOrder = !allowSelfMember || otherMemberName != this.memberSymbol_.Name;
      if (!this.Resolver.TryGetOtherMemberRelativeToContainer(
              otherMemberName,
              out otherMember,
              assertOrder)) {
        return null;
      }
    }

    return new AlignEndModel(method, constAlign, otherMember, fillByte);
  }

  public IIfAttribute? GetIf() {
    if (this.hasIf_) {
      return this.ifAttribute_;
    }

    this.hasIf_ = true;
    this.ifValidationStatus_ = IfConditionUtil.TryBind(
        this.memberSymbol_,
        this.containerSymbol_.TypedSymbol,
        this.containerSymbol_.SymbolCache,
        this.Resolver,
        out var boundIf,
        out this.ifOffendingAttrName_);
    return this.ifAttribute_ = boundIf;
  }

  internal IfValidationStatus GetIfValidationStatus(out string? attrName) {
    this.GetIf();
    attrName = this.ifOffendingAttrName_;
    return this.ifValidationStatus_;
  }

  public IPointerToAttribute? GetPointerTo() {
    if (this.hasPointerTo_) {
      return this.pointerTo_;
    }

    this.hasPointerTo_ = true;
    var attr =
        (IWPointerToAttribute?) this.memberSymbol_.GetAttribute<WPointerToAttribute>() ??
        this.memberSymbol_.GetAttribute<WPointerToOrNullAttribute>();
    if (attr == null) {
      return null;
    }

    if (!this.Resolver.TryGetAccessChainRelativeToContainer(
            attr.OtherMemberName,
            false,
            true,
            out var accessChain,
            out var targetTypeInfo)) {
      return null;
    }

    IChain<IAccessChainNode>? baseChain = null;
    if (!string.IsNullOrWhiteSpace(attr.Base) &&
        !this.Resolver.TryGetAccessChainRelativeToContainer(
            attr.Base!,
            false,
            true,
            out baseChain)) {
      return null;
    }

    var baseQueue =
        SchemaKeyParser.GetFirstMemberBaseQueue(this.memberSymbol_.Symbol) ??
        SchemaKeyModel.None;

    var seqTarget = targetTypeInfo as ISequenceTypeInfo;
    return this.pointerTo_ = new BoundPointerTo(
        accessChain,
        attr.NullValue,
        baseChain,
        baseQueue,
        attr.SelfRelative,
        attr.BytesPerUnit,
        attr.OffsetBias,
        attr.PointerOrigin,
        TargetIsSequence: seqTarget != null,
        TargetSequenceLengthName: seqTarget?.LengthName ?? "",
        TargetSequenceType: seqTarget?.SequenceType ?? default,
        TargetElementIsNullable: seqTarget?.ElementTypeInfo.IsNullable ?? false);
  }

  public IScopedSizeAttribute? GetScopedSize() {
    if (this.hasScopedSize_) {
      return this.scopedSize_;
    }

    this.hasScopedSize_ = true;
    if (this.memberSymbol_.GetAttribute<ScopedSizeAttribute>() is { } attr) {
      return this.scopedSize_ = new BoundScopedSize(
          attr.Method,
          attr.SizeType,
          attr.ConstSize,
          null,
          attr.IncludedHeaderBytes,
          attr.BytesPerUnit);
    }

    if (this.memberSymbol_.GetAttribute<RScopedSizeAttribute>() is { } rAttr &&
        this.Resolver.TryGetOtherMemberRelativeToContainer(
            rAttr.OtherMemberName,
            out var otherMember)) {
      return this.scopedSize_ = new BoundScopedSize(
          rAttr.Method,
          default,
          default,
          otherMember,
          rAttr.IncludedHeaderBytes,
          rAttr.BytesPerUnit);
    }

    return null;
  }

  public BoundSizeOfMember? GetSizeOfMember() {
    if (this.hasSizeOfMember_) {
      return this.sizeOfMember_;
    }

    this.hasSizeOfMember_ = true;
    var attr = this.memberSymbol_.GetAttribute<WSizeOfMemberAttribute>();
    if (attr == null ||
        !this.Resolver.TryGetAccessChainRelativeToContainer(
            attr.OtherMemberName,
            false,
            true,
            out var chain)) {
      return null;
    }

    return this.sizeOfMember_ = new BoundSizeOfMember(
        chain,
        attr.BytesPerUnit,
        attr.IncludedHeaderBytes);
  }

  public ISequenceLengthAttribute? GetSequenceLength() {
    if (this.hasSequenceLength_) {
      return this.sequenceLength_;
    }

    this.hasSequenceLength_ = true;
    if (this.memberSymbol_.GetAttribute<ElementCountAttribute>() is { } attr) {
      return this.sequenceLength_ = new BoundSequenceLength(
          attr.Method,
          attr.LengthType,
          null,
          attr.ConstLength);
    }

    if (this.memberSymbol_.GetAttribute<RElementCountAttribute>() is { } rAttr &&
        this.Resolver.TryGetReadTimeOnlySourceRelativeToContainer(
            rAttr.OtherMemberName,
            out var otherMember)) {
      return this.sequenceLength_ = new BoundSequenceLength(
          SequenceCountType.OtherMember,
          default,
          otherMember,
          default);
    }

    if (this.memberSymbol_.GetAttribute<SequenceByteCountAttribute>() is { } byteAttr) {
      return this.sequenceLength_ = new BoundSequenceLength(
          byteAttr.Method,
          byteAttr.LengthType,
          null,
          byteAttr.ConstByteCount,
          IsByteLength: true);
    }

    if (this.memberSymbol_.GetAttribute<RSequenceByteCountAttribute>() is { } rByteAttr &&
        this.Resolver.TryGetReadTimeOnlySourceRelativeToContainer(
            rByteAttr.OtherMemberName,
            out var byteMember)) {
      return this.sequenceLength_ = new BoundSequenceLength(
          SequenceCountType.OtherMember,
          default,
          byteMember,
          default,
          IsByteLength: true);
    }

    return null;
  }

  public IReadOnlyList<BoundLengthOfSequence> GetLengthOfSequences() {
    if (this.lengthOfSequences_ != null) {
      return this.lengthOfSequences_;
    }

    var results = new List<BoundLengthOfSequence>();
    foreach (var attr in this.memberSymbol_.GetAttributes<WElementCountOfAttribute>()) {
      if (this.Resolver.TryGetWriteTargetRelativeToContainer(
              attr.OtherMemberName,
              out var otherMember)) {
        results.Add(new BoundLengthOfSequence(otherMember, IsByteLength: false));
      }
    }
    foreach (var attr in this.memberSymbol_.GetAttributes<WSequenceByteCountOfAttribute>()) {
      if (this.Resolver.TryGetWriteTargetRelativeToContainer(
              attr.OtherMemberName,
              out var otherMember)) {
        results.Add(new BoundLengthOfSequence(otherMember, IsByteLength: true));
      }
    }

    return this.lengthOfSequences_ = results;
  }

  public IStringLengthAttribute? GetStringLength() {
    if (this.hasStringLength_) {
      return this.stringLength_;
    }

    this.hasStringLength_ = true;
    if (this.memberSymbol_.GetAttribute<CharCountAttribute>() is { } attr) {
      return this.stringLength_ = new BoundStringLength(
          attr.Method,
          attr.ImmediateLengthType,
          null,
          attr.ConstLength,
          IsByteLength: false,
          PadChar: attr.PadChar,
          TrimPadding: attr.TrimPadding);
    }

    if (this.memberSymbol_.GetAttribute<RCharCountAttribute>() is { } rAttr &&
        this.Resolver.TryGetReadTimeOnlySourceRelativeToContainer(
            rAttr.OtherMemberName,
            out var otherMember)) {
      return this.stringLength_ = new BoundStringLength(
          StringCountType.OtherMember,
          default,
          otherMember,
          default,
          IsByteLength: false,
          PadChar: rAttr.PadChar,
          TrimPadding: rAttr.TrimPadding);
    }

    if (this.memberSymbol_.GetAttribute<StringByteCountAttribute>() is { } byteAttr) {
      return this.stringLength_ = new BoundStringLength(
          byteAttr.Method,
          byteAttr.ImmediateLengthType,
          null,
          byteAttr.ConstByteCount,
          IsByteLength: true,
          PadChar: byteAttr.PadChar,
          TrimPadding: byteAttr.TrimPadding);
    }

    if (this.memberSymbol_.GetAttribute<RStringByteCountAttribute>() is { } rByteAttr &&
        this.Resolver.TryGetReadTimeOnlySourceRelativeToContainer(
            rByteAttr.OtherMemberName,
            out var byteMember)) {
      return this.stringLength_ = new BoundStringLength(
          StringCountType.OtherMember,
          default,
          byteMember,
          default,
          IsByteLength: true,
          PadChar: rByteAttr.PadChar,
          TrimPadding: rByteAttr.TrimPadding);
    }

    return null;
  }

  public IReadOnlyList<BoundLengthOfString> GetLengthOfStrings() {
    if (this.lengthOfStrings_ != null) {
      return this.lengthOfStrings_;
    }

    var results = new List<BoundLengthOfString>();
    foreach (var attr in this.memberSymbol_.GetAttributes<WCharCountOfAttribute>()) {
      if (this.Resolver.TryGetWriteTargetRelativeToContainer(
              attr.OtherMemberName,
              out var otherMember)) {
        results.Add(new BoundLengthOfString(otherMember, IsByteLength: false));
      }
    }
    foreach (var attr in this.memberSymbol_.GetAttributes<WStringByteCountOfAttribute>()) {
      if (this.Resolver.TryGetWriteTargetRelativeToContainer(
              attr.OtherMemberName,
              out var otherMember)) {
        results.Add(new BoundLengthOfString(otherMember, IsByteLength: true));
      }
    }

    return this.lengthOfStrings_ = results;
  }

  public IReadOnlyList<IMemberReference> GetHasValues() {
    if (this.hasValues_ != null) {
      return this.hasValues_;
    }

    var results = new List<IMemberReference>();
    foreach (var attr in this.memberSymbol_.GetAttributes<WHasValueAttribute>()) {
      if (this.Resolver.TryGetWriteTargetRelativeToContainer(
              attr.OtherMemberName,
              out var otherMember)) {
        results.Add(otherMember);
      }
    }

    return this.hasValues_ = results;
  }
}
