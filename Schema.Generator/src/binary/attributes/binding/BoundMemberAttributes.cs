using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.util.generators;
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

  private bool hasKeyedPointer_;
  private BoundKeyedPointer? keyedPointer_;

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

  private IReadOnlyList<HasValueTarget>? hasValues_;
  private bool hasValueFlagsChecked_;
  private EquatableArray<HasValueFlagEntry> hasValueFlags_;
  private HasValueFlagValidationStatus hasValueFlagsStatus_;
  private bool hasNullIfChecked_;
  private NullIfModel? nullIf_;
  private NullIfValidationStatus nullIfStatus_;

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

    var attrData = this.memberSymbol_.Symbol.GetAttributes().FirstOrDefault(a =>
        a.AttributeClass?.IsAttribute<WPointerToAttribute>() == true ||
        a.AttributeClass?.IsAttribute<WPointerToOrNullAttribute>() == true);

    if (!this.Resolver.TryGetAccessChainRelativeToContainer(
            attr.OtherMemberName,
            false,
            true,
            out var accessChain,
            out var targetTypeInfo)) {
      return null;
    }

    PointerAttributeParseHelper.ParseBaseModifiers(
        this.containerSymbol_,
        this.memberSymbol_,
        attrData,
        attr.Base,
        assertOrder: false,
        assertAllUseSchema: true,
        out var baseChain,
        out var baseDeferred,
        out var baseLabel);

    PointerAttributeParseHelper.ParseOriginModifiers(
        this.containerSymbol_,
        this.memberSymbol_,
        attr.PointerOrigin,
        attr.PointerOriginMember,
        assertOrder: false,
        usesReadNewConstruction: false,
        out var originMemberChain,
        out var hasConflictingOrigin,
        out var hasInvalidOriginMember,
        out _);

    var orNullAttr = attr as WPointerToOrNullAttribute;
    var nullWhenEmpty = orNullAttr?.NullWhenEmpty ?? false;
    PointerAttributeParseHelper.ParseBoolConditionModifier(
        this.containerSymbol_,
        this.memberSymbol_,
        orNullAttr?.NullWhen,
        out var nullWhenChain,
        out var hasInvalidNullWhen);
    PointerAttributeParseHelper.ParseBoolConditionModifier(
        this.containerSymbol_,
        this.memberSymbol_,
        orNullAttr?.NullIfNot,
        out var nullIfNotChain,
        out var hasInvalidNullIfNot);

    var seqTarget = targetTypeInfo as ISequenceTypeInfo;
    var targetIsString = targetTypeInfo is IStringTypeInfo;
    var targetElemSeqInfo = seqTarget?.ElementTypeInfo as ISequenceTypeInfo;
    var targetElemIsSeqOrStr =
        seqTarget?.ElementTypeInfo is IStringTypeInfo or ISequenceTypeInfo;

    return this.pointerTo_ = new BoundPointerTo(
        accessChain,
        attr.NullValue,
        baseChain,
        baseDeferred,
        baseLabel,
        attr.SelfRelative,
        attr.BytesPerUnit,
        attr.OffsetBias,
        attr.PointerOrigin,
        originMemberChain,
        nullWhenEmpty,
        nullWhenChain,
        nullIfNotChain,
        TargetIsSequence: seqTarget != null,
        TargetSequenceLengthName: seqTarget?.LengthName ?? "",
        TargetSequenceType: seqTarget?.SequenceType ?? default,
        TargetElementIsNullable: seqTarget?.ElementTypeInfo.IsNullable ?? false,
        TargetIsString: targetIsString,
        TargetElementIsSequenceOrString: targetElemIsSeqOrStr,
        TargetElementLengthName: targetElemSeqInfo?.LengthName ?? "",
        HasConflictingOrigin: hasConflictingOrigin,
        HasInvalidOriginMember: hasInvalidOriginMember,
        HasInvalidNullWhen: hasInvalidNullWhen,
        HasInvalidNullIfNot: hasInvalidNullIfNot);
  }

  public BoundKeyedPointer? GetKeyedPointer() {
    if (this.hasKeyedPointer_) {
      return this.keyedPointer_;
    }

    this.hasKeyedPointer_ = true;
    var count = 0;
    IWKeyedPointerAttribute? firstAttr = null;
    AttributeData? firstAttrData = null;
    KeyedPointerTargetKind targetKind = default;
    var nullWhenEmpty = false;
    string? nullWhenName = null;
    string? nullIfNotName = null;

    void Consider(IWKeyedPointerAttribute? attr, KeyedPointerTargetKind kind) {
      if (attr == null) {
        return;
      }

      if (count == 0) {
        firstAttr = attr;
        targetKind = kind;
      }
      ++count;
    }

    var labelAttr = this.memberSymbol_.GetAttribute<WPointerToLabelAttribute>();
    var labelOrNullAttr = this.memberSymbol_.GetAttribute<WPointerToLabelOrNullAttribute>();
    var defAttr = this.memberSymbol_.GetAttribute<WPointerToDeferredAttribute>();
    var defOrNullAttr = this.memberSymbol_.GetAttribute<WPointerToDeferredOrNullAttribute>();

    Consider(labelAttr, KeyedPointerTargetKind.LABEL);
    Consider(labelOrNullAttr, KeyedPointerTargetKind.LABEL);
    Consider(defAttr, KeyedPointerTargetKind.DEFERRED);
    Consider(defOrNullAttr, KeyedPointerTargetKind.DEFERRED);

    if (firstAttr == null) {
      return null;
    }

    if (labelOrNullAttr != null && ReferenceEquals(firstAttr, labelOrNullAttr)) {
      nullWhenName = labelOrNullAttr.NullWhen;
      nullIfNotName = labelOrNullAttr.NullIfNot;
    } else if (defOrNullAttr != null && ReferenceEquals(firstAttr, defOrNullAttr)) {
      nullWhenEmpty = defOrNullAttr.NullWhenEmpty;
      nullWhenName = defOrNullAttr.NullWhen;
      nullIfNotName = defOrNullAttr.NullIfNot;
    }

    foreach (var ad in this.memberSymbol_.Symbol.GetAttributes()) {
      var cls = ad.AttributeClass;
      if (cls == null) {
        continue;
      }

      if (cls.IsAttribute<WPointerToLabelAttribute>() ||
          cls.IsAttribute<WPointerToLabelOrNullAttribute>() ||
          cls.IsAttribute<WPointerToDeferredAttribute>() ||
          cls.IsAttribute<WPointerToDeferredOrNullAttribute>()) {
        firstAttrData = ad;
        break;
      }
    }

    var targetKey = SchemaKeyModel.None;
    var hasValidTargetKey =
        firstAttrData != null &&
        SchemaKeyParser.TryParseKeyedPointerAttribute(firstAttrData, out targetKey);

    PointerAttributeParseHelper.ParseBaseModifiers(
        this.containerSymbol_,
        this.memberSymbol_,
        firstAttrData,
        firstAttr.Base,
        assertOrder: false,
        assertAllUseSchema: true,
        out var baseChain,
        out var baseDeferred,
        out var baseLabel);

    PointerAttributeParseHelper.ParseOriginModifiers(
        this.containerSymbol_,
        this.memberSymbol_,
        firstAttr.PointerOrigin,
        firstAttr.PointerOriginMember,
        assertOrder: false,
        usesReadNewConstruction: false,
        out var originMemberChain,
        out var hasConflictingOrigin,
        out var hasInvalidOriginMember,
        out _);

    PointerAttributeParseHelper.ParseBoolConditionModifier(
        this.containerSymbol_,
        this.memberSymbol_,
        nullWhenName,
        out var nullWhenChain,
        out var hasInvalidNullWhen);
    PointerAttributeParseHelper.ParseBoolConditionModifier(
        this.containerSymbol_,
        this.memberSymbol_,
        nullIfNotName,
        out var nullIfNotChain,
        out var hasInvalidNullIfNot);

    return this.keyedPointer_ = new BoundKeyedPointer(
        targetKind,
        hasValidTargetKey ? targetKey : SchemaKeyModel.None,
        firstAttr.NullValue,
        baseChain,
        baseDeferred,
        baseLabel,
        firstAttr.SelfRelative,
        firstAttr.BytesPerUnit,
        firstAttr.OffsetBias,
        firstAttr.PointerOrigin,
        originMemberChain,
        nullWhenEmpty,
        nullWhenChain,
        nullIfNotChain,
        HasInvalidTargetKey: !hasValidTargetKey,
        HasConflictingOrigin: hasConflictingOrigin,
        HasInvalidOriginMember: hasInvalidOriginMember,
        HasInvalidNullWhen: hasInvalidNullWhen,
        HasInvalidNullIfNot: hasInvalidNullIfNot,
        HasMultipleKeyedPointers: count > 1);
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

  public IReadOnlyList<HasValueTarget> GetHasValues() {
    if (this.hasValues_ != null) {
      return this.hasValues_;
    }

    var results = new List<HasValueTarget>();
    foreach (var attr in this.memberSymbol_.GetAttributes<WHasValueAttribute>()) {
      if (this.Resolver.TryGetWriteTargetRelativeToContainer(
              attr.OtherMemberName,
              out var otherMember)) {
        results.Add(new HasValueTarget(otherMember, ExpectNull: false));
      }
    }
    foreach (var attr in this.memberSymbol_.GetAttributes<WIsNullAttribute>()) {
      if (this.Resolver.TryGetWriteTargetRelativeToContainer(
              attr.OtherMemberName,
              out var otherMember)) {
        results.Add(new HasValueTarget(otherMember, ExpectNull: true));
      }
    }

    return this.hasValues_ = results;
  }

  internal EquatableArray<HasValueFlagEntry> GetHasValueFlags(
      ITypeInfo? memberTypeInfo,
      IMemberType memberType,
      out HasValueFlagValidationStatus status) {
    if (!this.hasValueFlagsChecked_) {
      this.hasValueFlagsChecked_ = true;
      this.hasValueFlagsStatus_ = HasValueFlagUtil.TryBindAll(
          this.memberSymbol_,
          memberTypeInfo,
          memberType,
          this.Resolver,
          out this.hasValueFlags_);
    }

    status = this.hasValueFlagsStatus_;
    return this.hasValueFlags_;
  }

  internal NullIfModel? GetNullIf(
      ITypeInfo? memberTypeInfo,
      IMemberType memberType,
      out NullIfValidationStatus status) {
    if (!this.hasNullIfChecked_) {
      this.hasNullIfChecked_ = true;
      this.nullIfStatus_ = NullIfUtil.TryBind(
          this.memberSymbol_,
          memberTypeInfo,
          memberType,
          out this.nullIf_);
    }

    status = this.nullIfStatus_;
    return this.nullIf_;
  }
}
