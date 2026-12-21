using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.attributes;
using schema.binary.steps;
using schema.util.generators;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.text.emitters;

internal static class StructOfArraysCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;
  private const string WRITER_ = BinarySchemaWriterGenerator.WRITER;

  public static bool ShouldEmitHelpers(IBinarySchemaContainer container)
    => !container.IsAbstract &&
       (container.IsStructOfArraysTarget || container.HasGenerateStructOfArraysAttribute);

  public static bool EmitHelpers(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      bool wroteBodyBefore) {
    if (!ShouldEmitHelpers(container)) {
      return false;
    }

    var vis = container.HasGenerateStructOfArraysAttribute ? "public" : "internal";
    var elemType = container.Type.FullTypeKey;
    var wroteAny = false;

    void EnsureGap() {
      if (wroteAny || wroteBodyBefore) {
        sw.WriteLine("");
      }
      wroteAny = true;
    }

    if (container.NeedsRead) {
      EnsureGap();
      if (container.ReadNewModel is { UsesReadNewConstruction: true } readNew) {
        sw.EnterBlock(
            $"{vis} static void ReadStructOfArraysNew(IBinaryReader {READER_}, Span<{elemType}> items)");
        EmitReadNewSoaBody_(sw, container, steps, readNew, "items");
        sw.ExitBlock();
      } else {
        sw.EnterBlock(
            $"{vis} static void ReadStructOfArrays(IBinaryReader {READER_}, Span<{elemType}> items)");
        EmitMutableReadBody_(sw, container, steps, "items");
        sw.ExitBlock();
      }
    }

    if (container.NeedsWrite) {
      EnsureGap();
      sw.EnterBlock(
          $"{vis} static void WriteStructOfArrays(IBinaryWriter {WRITER_}, ReadOnlySpan<{elemType}> items)");
      EmitWriteBody_(sw, container, steps, "items");
      sw.ExitBlock();
    }

    return wroteAny;
  }

  public static void EmitInlineReadLoop(
      ISourceWriter sw,
      IBinarySchemaContainer externalContainer,
      string spanExpr) {
    sw.EnterBlock();
    sw.WriteLine($"var _soaItems = {spanExpr};");
    EmitMutableReadBody_(sw, externalContainer, externalContainer.ToBinarySteps(), "_soaItems");
    sw.ExitBlock();
  }

  public static void EmitInlineWriteLoop(
      ISourceWriter sw,
      IBinarySchemaContainer externalContainer,
      string spanExpr) {
    sw.EnterBlock();
    sw.WriteLine($"var _soaItems = {spanExpr};");
    EmitWriteBody_(sw, externalContainer, externalContainer.ToBinarySteps(), "_soaItems");
    sw.ExitBlock();
  }

  public static void EmitReadSoa(
      ISourceWriter sw,
      SequenceTarget target,
      string countExpr,
      bool isUntilEof = false) {
    var arrayType = target.SequenceTypeInfo;
    var elemType = target.ElementType;

    if (elemType is IKnownStructMemberType ks) {
      EmitReadKnownStructSoa_(sw, target, ks, countExpr, isUntilEof);
      return;
    }

    if (elemType is not IContainerMemberType containerElem) {
      throw new NotSupportedException(
          $"Unsupported [StructOfArrays] element type on member '{target.Member.Name}'.");
    }

    var elemTypeName = arrayType.ElementNonNullableQualifiedName;
    var isStruct = containerElem.IsStruct;
    var useStaticReadNew = !containerElem.ImplementsInstanceRead &&
                           containerElem.HasStaticReadNew;
    var seqType = target.Kind;

    if (useStaticReadNew) {
      EmitReadNewSoaCall_(sw, target, elemTypeName, countExpr, isUntilEof);
      return;
    }

    var needsPostCommitArray =
        !target.HasExplicitTarget &&
        seqType is SequenceType.IMMUTABLE_ARRAY or SequenceType.READ_ONLY_MEMORY;

    if (needsPostCommitArray) {
      sw.EnterBlock();
      var initExpr = isUntilEof
          ? isStruct
              ? $"new {elemTypeName}[{countExpr}]"
              : $"new {elemTypeName}[{countExpr}]"
          : seqType == SequenceType.IMMUTABLE_ARRAY
              ? $"{target.Target}.ToArray()"
              : $"{target.Target}.Span.ToArray()";
      if (!isUntilEof && seqType == SequenceType.READ_ONLY_MEMORY) {
        initExpr = $"{target.Target}.Span.ToArray()";
      }
      sw.WriteLine($"var _soaArr = {initExpr};");
      if (!isStruct) {
        sw.WriteLine($"SequencesUtil.EnsureClassElementsInitialized<{elemTypeName}>(_soaArr.AsSpan());");
      }
      EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaArr.AsSpan()");
      EmitInvokeReadHelpers_(sw, containerElem, elemTypeName, "_soaArr.AsSpan()");
      if (isUntilEof) {
        target.EmitCommitFromArray(sw, "_soaArr");
      }
      sw.ExitBlock();
      return;
    }

    if (target.HasExplicitTarget ||
        seqType is SequenceType.MUTABLE_ARRAY or SequenceType.MEMORY) {
      var directSpanExpr = target.HasExplicitTarget || seqType == SequenceType.MUTABLE_ARRAY
          ? $"{target.Target}.AsSpan()"
          : $"{target.Target}.Span";
      if (!isStruct) {
        sw.WriteLine($"SequencesUtil.EnsureClassElementsInitialized<{elemTypeName}>({directSpanExpr});");
      }
      if (containerElem.IsChild || containerElem.IsIndexed || !containerElem.HasSoaHelpers) {
        sw.EnterBlock();
        sw.WriteLine($"var _soaSpan = {directSpanExpr};");
        EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaSpan");
        EmitInvokeReadHelpers_(sw, containerElem, elemTypeName, "_soaSpan");
        sw.ExitBlock();
      } else {
        EmitInvokeReadHelpers_(sw, containerElem, elemTypeName, directSpanExpr);
      }
      return;
    }

    if (seqType == SequenceType.MUTABLE_LIST) {
      if (!isStruct) {
        sw.WriteLine($"SequencesUtil.PrepareClassListForSoaRead<{elemTypeName}>({target.Target}, {countExpr});");
        sw.WriteLine("#if NET8_0_OR_GREATER");
        sw.EnterBlock();
        sw.WriteLine($"var _soaSpan = System.Runtime.InteropServices.CollectionsMarshal.AsSpan({target.Target});");
        EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaSpan");
        EmitInvokeReadHelpers_(sw, containerElem, elemTypeName, "_soaSpan");
        sw.ExitBlock();
        sw.WriteLine("#else");
        sw.EnterBlock();
        sw.WriteLine($"var _soaArr = {target.Target}.ToArray();");
        EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaArr.AsSpan()");
        EmitInvokeReadHelpers_(sw, containerElem, elemTypeName, "_soaArr.AsSpan()");
        sw.ExitBlock();
        sw.WriteLine("#endif");
      } else {
        sw.WriteLine("#if NET8_0_OR_GREATER");
        sw.EnterBlock();
        sw.WriteLine($"SequencesUtil.PrepareListForOverwrite({target.Target}, {countExpr});");
        sw.WriteLine($"var _soaSpan = System.Runtime.InteropServices.CollectionsMarshal.AsSpan({target.Target});");
        EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaSpan");
        EmitInvokeReadHelpers_(sw, containerElem, elemTypeName, "_soaSpan");
        sw.ExitBlock();
        sw.WriteLine("#else");
        sw.EnterBlock();
        sw.WriteLine($"var _soaArr = new {elemTypeName}[{countExpr}];");
        EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaArr.AsSpan()");
        EmitInvokeReadHelpers_(sw, containerElem, elemTypeName, "_soaArr.AsSpan()");
        sw.WriteLine($"SequencesUtil.SetListFromArray({target.Target}, _soaArr);");
        sw.ExitBlock();
        sw.WriteLine("#endif");
      }
      return;
    }

    throw new NotSupportedException(
        $"Unsupported [StructOfArrays] sequence container '{seqType}'.");
  }

  public static void EmitWriteSoa(
      ISourceWriter sw,
      SequenceTarget target,
      string writerName) {
    var arrayType = target.SequenceTypeInfo;
    var elemType = target.ElementType;

    if (elemType is IKnownStructMemberType ks) {
      EmitWriteKnownStructSoa_(sw, target, ks, writerName);
      return;
    }

    if (elemType is not IContainerMemberType containerElem) {
      throw new NotSupportedException(
          $"Unsupported [StructOfArrays] element type on member '{target.Member.Name}'.");
    }

    var elemTypeName = arrayType.ElementNonNullableQualifiedName;
    var seqType = target.Kind;
    var needsChildOrIndex = containerElem.IsChild || containerElem.IsIndexed;

    void EmitInvokeWithReadOnlySpan(string roSpanExpr, string? mutableSpanExpr = null) {
      if (needsChildOrIndex && !containerElem.IsStruct && mutableSpanExpr != null) {
        sw.EnterBlock();
        sw.WriteLine($"var _soaSpan = {mutableSpanExpr};");
        EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaSpan");
        EmitInvokeWriteHelpers_(sw, containerElem, elemTypeName, writerName, "_soaSpan");
        sw.ExitBlock();
      } else if (needsChildOrIndex && containerElem.IsStruct) {
        sw.EnterBlock();
        sw.WriteLine($"var _soaArr = ({roSpanExpr}).ToArray();");
        EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaArr.AsSpan()");
        EmitInvokeWriteHelpers_(sw, containerElem, elemTypeName, writerName, "_soaArr.AsSpan()");
        sw.ExitBlock();
      } else if (needsChildOrIndex && !containerElem.IsStruct) {
        // ReadOnlyMemory<Class> / ImmutableArray<Class> / IReadOnlyList<Class>: items inside can have Parent/Index assigned.
        sw.EnterBlock();
        sw.WriteLine($"var _soaArr = ({roSpanExpr}).ToArray();");
        EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaArr.AsSpan()");
        EmitInvokeWriteHelpers_(sw, containerElem, elemTypeName, writerName, "_soaArr.AsSpan()");
        sw.ExitBlock();
      } else {
        EmitInvokeWriteHelpers_(sw, containerElem, elemTypeName, writerName, roSpanExpr);
      }
    }

    switch (seqType) {
      case SequenceType.MUTABLE_ARRAY:
        EmitInvokeWithReadOnlySpan($"{target.Target}.AsSpan()", $"{target.Target}.AsSpan()");
        return;
      case SequenceType.MEMORY:
        EmitInvokeWithReadOnlySpan($"{target.Target}.Span", $"{target.Target}.Span");
        return;
      case SequenceType.READ_ONLY_MEMORY:
        EmitInvokeWithReadOnlySpan($"{target.Target}.Span");
        return;
      case SequenceType.IMMUTABLE_ARRAY:
        sw.WriteLine("#if NET8_0_OR_GREATER");
        EmitInvokeWithReadOnlySpan($"{target.Target}.AsSpan()");
        sw.WriteLine("#else");
        EmitInvokeWithReadOnlySpan($"{target.Target}.ToArray().AsSpan()");
        sw.WriteLine("#endif");
        return;
      case SequenceType.MUTABLE_LIST:
        sw.WriteLine("#if NET8_0_OR_GREATER");
        EmitInvokeWithReadOnlySpan(
            $"System.Runtime.InteropServices.CollectionsMarshal.AsSpan({target.Target})",
            $"System.Runtime.InteropServices.CollectionsMarshal.AsSpan({target.Target})");
        sw.WriteLine("#else");
        sw.EnterBlock();
        sw.WriteLine($"var _soaArr = {target.Target}.ToArray();");
        if (needsChildOrIndex) {
          EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaArr.AsSpan()");
        }
        EmitInvokeWriteHelpers_(sw, containerElem, elemTypeName, writerName, "_soaArr.AsSpan()");
        sw.ExitBlock();
        sw.WriteLine("#endif");
        return;
      case SequenceType.READ_ONLY_LIST:
        sw.EnterBlock();
        sw.WriteLine($"var _soaArr = System.Linq.Enumerable.ToArray({target.Target});");
        if (needsChildOrIndex) {
          EmitChildAndIndexedSetup_(sw, target, containerElem, "_soaArr.AsSpan()");
        }
        EmitInvokeWriteHelpers_(sw, containerElem, elemTypeName, writerName, "_soaArr.AsSpan()");
        sw.ExitBlock();
        return;
      default:
        throw new NotSupportedException(
            $"Unsupported [StructOfArrays] write container '{seqType}'.");
    }
  }

  private static void EmitReadNewSoaCall_(
      ISourceWriter sw,
      SequenceTarget target,
      string elemTypeName,
      string countExpr,
      bool isUntilEof) {
    var seqType = target.Kind;
    if (!isUntilEof &&
        !target.HasExplicitTarget &&
        seqType is SequenceType.IMMUTABLE_ARRAY or SequenceType.READ_ONLY_MEMORY) {
      var compareSpanExpr = seqType == SequenceType.READ_ONLY_MEMORY
          ? $"{target.Target}.Span"
          : target.Target;
      sw.EnterBlock();
      sw.WriteLine($"var _soaExpected = new {elemTypeName}[{countExpr}];");
      sw.WriteLine($"{elemTypeName}.ReadStructOfArraysNew({READER_}, _soaExpected.AsSpan());");
      sw.WriteLine($"var _soaActual = {compareSpanExpr};");
      sw.EnterBlock("for (var _i = 0; _i < _soaExpected.Length; ++_i)");
      sw.WriteLine("Asserts.Equal(_soaActual[_i], _soaExpected[_i]);");
      sw.ExitBlock();
      sw.ExitBlock();
      return;
    }

    if (isUntilEof &&
        seqType is SequenceType.IMMUTABLE_ARRAY or SequenceType.READ_ONLY_MEMORY) {
      sw.EnterBlock();
      sw.WriteLine($"var _soaArr = new {elemTypeName}[{countExpr}];");
      sw.WriteLine($"{elemTypeName}.ReadStructOfArraysNew({READER_}, _soaArr.AsSpan());");
      target.EmitCommitFromArray(sw, "_soaArr");
      sw.ExitBlock();
      return;
    }

    if (target.HasExplicitTarget ||
        seqType is SequenceType.MUTABLE_ARRAY or SequenceType.MEMORY) {
      var directSpanExpr = target.HasExplicitTarget || seqType == SequenceType.MUTABLE_ARRAY
          ? $"{target.Target}.AsSpan()"
          : $"{target.Target}.Span";
      sw.WriteLine($"{elemTypeName}.ReadStructOfArraysNew({READER_}, {directSpanExpr});");
      return;
    }

    if (seqType == SequenceType.MUTABLE_LIST) {
      sw.WriteLine("#if NET8_0_OR_GREATER");
      sw.EnterBlock();
      sw.WriteLine($"SequencesUtil.PrepareListForOverwrite({target.Target}, {countExpr});");
      sw.WriteLine(
          $"{elemTypeName}.ReadStructOfArraysNew({READER_}, System.Runtime.InteropServices.CollectionsMarshal.AsSpan({target.Target}));");
      sw.ExitBlock();
      sw.WriteLine("#else");
      sw.EnterBlock();
      sw.WriteLine($"var _soaArr = new {elemTypeName}[{countExpr}];");
      sw.WriteLine($"{elemTypeName}.ReadStructOfArraysNew({READER_}, _soaArr.AsSpan());");
      sw.WriteLine($"SequencesUtil.SetListFromArray({target.Target}, _soaArr);");
      sw.ExitBlock();
      sw.WriteLine("#endif");
      return;
    }

    throw new NotSupportedException(
        $"Unsupported [StructOfArrays] ReadNew sequence container '{seqType}'.");
  }

  private static void EmitInvokeReadHelpers_(
      ISourceWriter sw,
      IContainerMemberType containerElem,
      string elemTypeName,
      string spanExpr) {
    if (containerElem.ExternalSoaContainer != null) {
      EmitInlineReadLoop(sw, containerElem.ExternalSoaContainer, spanExpr);
    } else {
      sw.WriteLine($"{elemTypeName}.ReadStructOfArrays({READER_}, {spanExpr});");
    }
  }

  private static void EmitInvokeWriteHelpers_(
      ISourceWriter sw,
      IContainerMemberType containerElem,
      string elemTypeName,
      string writerName,
      string spanExpr) {
    if (containerElem.ExternalSoaContainer != null) {
      EmitInlineWriteLoop(sw, containerElem.ExternalSoaContainer, spanExpr);
    } else {
      sw.WriteLine($"{elemTypeName}.WriteStructOfArrays({writerName}, {spanExpr});");
    }
  }

  private static void EmitChildAndIndexedSetup_(
      ISourceWriter sw,
      SequenceTarget target,
      IContainerMemberType containerElem,
      string spanExpr) {
    if (!containerElem.IsChild && !containerElem.IsIndexed) {
      return;
    }

    sw.EnterBlock($"for (var _k = 0; _k < {spanExpr}.Length; ++_k)");
    var refPrefix = containerElem.IsStruct ? "ref var _item = ref " : "var _item = ";
    sw.WriteLine($"{refPrefix}{spanExpr}[_k];");
    if (containerElem.IsChild) {
      sw.WriteLine($"_item.Parent = {target.SelfAccessor};");
    }
    if (containerElem.IsIndexed) {
      sw.WriteLine("_item.Index = _k;");
    }
    sw.ExitBlock();
  }

  private static void EmitReadKnownStructSoa_(
      ISourceWriter sw,
      SequenceTarget target,
      IKnownStructMemberType ks,
      string countExpr,
      bool isUntilEof) {
    var arrayType = target.SequenceTypeInfo;
    var seqType = target.Kind;
    var ksTypeName = ks.NonNullableQualifiedName;
    var components = GetKnownStructComponents_(ks);
    var targetPrefix = CodegenFormatting.GetTargetPrefix(target.SelfAccessor);
    var singleReadExpr = GetKnownStructComponentReadExpr_(ks, targetPrefix);

    if (ks.IsReadOnly &&
        !target.HasExplicitTarget &&
        seqType is SequenceType.IMMUTABLE_ARRAY or SequenceType.READ_ONLY_MEMORY) {
      var compareSpanExpr = seqType == SequenceType.READ_ONLY_MEMORY
          ? $"{target.Target}.Span"
          : target.Target;
      sw.EnterBlock();
      sw.WriteLine($"var _soaExpected = new {ksTypeName}[{countExpr}];");
      foreach (var comp in components) {
        sw.EnterBlock("for (var _i = 0; _i < _soaExpected.Length; ++_i)");
        sw.WriteLine($"_soaExpected[_i].{comp} = {singleReadExpr};");
        sw.ExitBlock();
      }
      sw.WriteLine($"var _soaActual = {compareSpanExpr};");
      sw.EnterBlock("for (var _i = 0; _i < _soaExpected.Length; ++_i)");
      sw.WriteLine("Asserts.Equal(_soaActual[_i], _soaExpected[_i]);");
      sw.ExitBlock();
      sw.ExitBlock();
      return;
    }

    if (seqType == SequenceType.IMMUTABLE_ARRAY || seqType == SequenceType.READ_ONLY_MEMORY) {
      if (target.HasExplicitTarget) {
        EmitLoopOverMutableSpan($"{target.Target}.AsSpan()");
      } else {
        sw.EnterBlock();
        sw.WriteLine($"var _soaArr = new {ksTypeName}[{countExpr}];");
        EmitLoopOverMutableSpan("_soaArr.AsSpan()");
        target.EmitCommitFromArray(sw, "_soaArr");
        sw.ExitBlock();
      }
      return;
    }

    if (seqType == SequenceType.MUTABLE_ARRAY) {
      EmitLoopOverMutableSpan($"{target.Target}.AsSpan()");
      return;
    }

    if (seqType == SequenceType.MEMORY) {
      EmitLoopOverMutableSpan($"{target.Target}.Span");
      return;
    }

    if (seqType == SequenceType.MUTABLE_LIST) {
      sw.WriteLine("#if NET8_0_OR_GREATER");
      sw.EnterBlock();
      sw.WriteLine($"SequencesUtil.PrepareListForOverwrite({target.Target}, {countExpr});");
      EmitLoopOverMutableSpan($"System.Runtime.InteropServices.CollectionsMarshal.AsSpan({target.Target})");
      sw.ExitBlock();
      sw.WriteLine("#else");
      sw.EnterBlock();
      sw.WriteLine($"var _soaArr = new {ksTypeName}[{countExpr}];");
      EmitLoopOverMutableSpan("_soaArr.AsSpan()");
      sw.WriteLine($"SequencesUtil.SetListFromArray({target.Target}, _soaArr);");
      sw.ExitBlock();
      sw.WriteLine("#endif");
      return;
    }

    throw new NotSupportedException(
        $"Unsupported [StructOfArrays] KnownStruct sequence container '{seqType}'.");

    void EmitLoopOverMutableSpan(string spanExpr) {
      sw.EnterBlock();
      sw.WriteLine($"var _soaSpan = {spanExpr};");
      foreach (var comp in components) {
        sw.EnterBlock("for (var _i = 0; _i < _soaSpan.Length; ++_i)");
        sw.WriteLine($"_soaSpan[_i].{comp} = {singleReadExpr};");
        sw.ExitBlock();
      }
      sw.ExitBlock();
    }
  }

  private static void EmitWriteKnownStructSoa_(
      ISourceWriter sw,
      SequenceTarget target,
      IKnownStructMemberType ks,
      string writerName) {
    var seqType = target.Kind;
    var components = GetKnownStructComponents_(ks);
    var targetPrefix = CodegenFormatting.GetTargetPrefix(target.SelfAccessor);

    string FormatSingleWrite(string valExpr) {
      if (ks.DynamicFormatNumberChain is { } dynNumChain) {
        var fmtExpr = CodegenFormatting.FormatMemberAccess(dynNumChain.RawPath, targetPrefix);
        return $"{writerName}.WriteSingle({valExpr}, {fmtExpr})";
      }
      if (ks.NumberFormat is not (NumberType.Undefined or NumberType.Single)) {
        return $"{writerName}.WriteSingle({valExpr}, NumberType.{ks.NumberFormat})";
      }
      return $"{writerName}.WriteSingle({valExpr})";
    }

    void EmitLoopOverReadOnlySpan(string roSpanExpr) {
      sw.EnterBlock();
      sw.WriteLine($"var _soaSpan = {roSpanExpr};");
      foreach (var comp in components) {
        sw.EnterBlock("for (var _i = 0; _i < _soaSpan.Length; ++_i)");
        sw.WriteLine($"{FormatSingleWrite($"_soaSpan[_i].{comp}")};");
        sw.ExitBlock();
      }
      sw.ExitBlock();
    }

    switch (seqType) {
      case SequenceType.MUTABLE_ARRAY:
        EmitLoopOverReadOnlySpan($"{target.Target}.AsSpan()");
        return;
      case SequenceType.MEMORY:
      case SequenceType.READ_ONLY_MEMORY:
        EmitLoopOverReadOnlySpan($"{target.Target}.Span");
        return;
      case SequenceType.IMMUTABLE_ARRAY:
        sw.WriteLine("#if NET8_0_OR_GREATER");
        EmitLoopOverReadOnlySpan($"{target.Target}.AsSpan()");
        sw.WriteLine("#else");
        EmitLoopOverReadOnlySpan($"{target.Target}.ToArray().AsSpan()");
        sw.WriteLine("#endif");
        return;
      case SequenceType.MUTABLE_LIST:
        sw.WriteLine("#if NET8_0_OR_GREATER");
        EmitLoopOverReadOnlySpan($"System.Runtime.InteropServices.CollectionsMarshal.AsSpan({target.Target})");
        sw.WriteLine("#else");
        EmitLoopOverReadOnlySpan($"{target.Target}.ToArray().AsSpan()");
        sw.WriteLine("#endif");
        return;
      case SequenceType.READ_ONLY_LIST:
        EmitLoopOverReadOnlySpan($"System.Linq.Enumerable.ToArray({target.Target}).AsSpan()");
        return;
      default:
        throw new NotSupportedException(
            $"Unsupported [StructOfArrays] KnownStruct write container '{seqType}'.");
    }
  }

  private static string GetKnownStructComponentReadExpr_(
      IKnownStructMemberType ks,
      string targetPrefix) {
    if (ks.DynamicFormatNumberChain is { } dynNumChain) {
      var fmtExpr = CodegenFormatting.FormatMemberAccess(dynNumChain.RawPath, targetPrefix);
      return $"{READER_}.ReadSingle({fmtExpr})";
    }

    if (ks.NumberFormat is not (NumberType.Undefined or NumberType.Single)) {
      return $"{READER_}.ReadSingle(NumberType.{ks.NumberFormat})";
    }

    return $"{READER_}.ReadSingle()";
  }

  private static IReadOnlyList<string> GetKnownStructComponents_(IKnownStructMemberType ks)
    => ks.KnownStruct switch {
        KnownStruct.VECTOR2 => ["X", "Y"],
        KnownStruct.VECTOR3 => ["X", "Y", "Z"],
        KnownStruct.VECTOR4 or KnownStruct.QUATERNION => ["X", "Y", "Z", "W"],
        KnownStruct.MATRIX3X2 => ks.IsColumnMajor
            ? ["M11", "M21", "M31", "M12", "M22", "M32"]
            : ["M11", "M12", "M21", "M22", "M31", "M32"],
        KnownStruct.MATRIX4X4 => ks.IsColumnMajor
            ? [
                "M11", "M21", "M31", "M41",
                "M12", "M22", "M32", "M42",
                "M13", "M23", "M33", "M43",
                "M14", "M24", "M34", "M44"
            ]
            : [
                "M11", "M12", "M13", "M14",
                "M21", "M22", "M23", "M24",
                "M31", "M32", "M33", "M34",
                "M41", "M42", "M43", "M44"
            ],
        _ => throw new NotSupportedException($"Unsupported KnownStruct: {ks.KnownStruct}"),
    };

  private static void EmitMutableReadBody_(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      string spanVar) {
    sw.EnterBlock($"if ({spanVar}.IsEmpty)");
    sw.WriteLine("return;");
    sw.ExitBlock();

    DecomposeContainerSteps_(
        container,
        steps,
        out var containerEndianness,
        out _,
        out var planes,
        out var containerTailSteps);

    if (containerEndianness != null) {
      sw.WriteLine(
          $"{READER_}.PushContainerEndianness({CodegenFormatting.FormatEndiannessArg(containerEndianness, "this")});");
    }

    foreach (var plane in planes) {
      foreach (var preStep in plane.PreSteps) {
        BinarySchemaReaderGenerator.EmitSteps(sw, [preStep], false, "_e.");
      }

      if (plane.MemberEndianness != null) {
        sw.WriteLine(
            $"{READER_}.PushMemberEndianness({CodegenFormatting.FormatEndiannessArg(plane.MemberEndianness, "this")});");
      }

      sw.EnterBlock($"for (var _i = 0; _i < {spanVar}.Length; ++_i)");
      if (container.IsValueType) {
        sw.WriteLine($"ref var _e = ref {spanVar}[_i];");
      } else {
        sw.WriteLine($"var _e = {spanVar}[_i];");
      }
      BinarySchemaReaderGenerator.EmitSteps(sw, plane.CoreSteps, true, "_e.");
      sw.ExitBlock();

      if (plane.MemberEndianness != null) {
        sw.WriteLine($"{READER_}.PopEndianness();");
      }

      foreach (var postStep in plane.PostSteps) {
        BinarySchemaReaderGenerator.EmitSteps(sw, [postStep], false, "_e.");
      }
    }

    if (containerTailSteps.Count > 0) {
      BinarySchemaReaderGenerator.EmitSteps(sw, containerTailSteps, false, "_e.");
    }

    if (containerEndianness != null) {
      sw.WriteLine($"{READER_}.PopEndianness();");
    }

    if (container.AssertMethods.Any(a => a.IsValid)) {
      sw.EnterBlock($"for (var _i = 0; _i < {spanVar}.Length; ++_i)");
      if (container.IsValueType) {
        sw.WriteLine($"ref var _e = ref {spanVar}[_i];");
      } else {
        sw.WriteLine($"var _e = {spanVar}[_i];");
      }
      ValidationCodegen.EmitContainerValidations(sw, container, "_e");
      sw.ExitBlock();
    }
  }

  private static void EmitReadNewSoaBody_(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      ReadNewModel readNew,
      string spanVar) {
    sw.EnterBlock($"if ({spanVar}.IsEmpty)");
    sw.WriteLine("return;");
    sw.ExitBlock();

    var hasListInit = false;
    foreach (var member in container.Members) {
      if (member is not ISchemaValueMember { IsSkipped: false } vm ||
          string.IsNullOrEmpty(vm.MemberTypeQualifiedName)) {
        continue;
      }

      var cleanName = vm.Name.TrimStart('@');
      if (vm.IsPosition && vm.MemberType.IsReadOnly) {
        sw.WriteLine($"var _posAssert_{cleanName} = new long?[{spanVar}.Length];");
        continue;
      }

      sw.WriteLine($"var _soa_{cleanName} = {FormatSoaPlaneArrayAllocation_(vm.MemberTypeQualifiedName, $"{spanVar}.Length")};");
      if (vm.MemberType is ISequenceMemberType {
              SequenceType: SequenceType.MUTABLE_LIST,
              IsNullable: false
          }) {
        hasListInit = true;
      }
    }

    if (hasListInit) {
      sw.EnterBlock($"for (var _i = 0; _i < {spanVar}.Length; ++_i)");
      foreach (var member in container.Members) {
        if (member is ISchemaValueMember {
                IsSkipped: false,
                MemberType: ISequenceMemberType {
                    SequenceType: SequenceType.MUTABLE_LIST,
                    IsNullable: false
                } listSeq
            } vm) {
          var cleanName = vm.Name.TrimStart('@');
          sw.WriteLine($"_soa_{cleanName}[_i] = new {listSeq.NonNullableQualifiedName}();");
        }
      }
      sw.ExitBlock();
    }

    DecomposeContainerSteps_(
        container,
        steps,
        out var containerEndianness,
        out _,
        out var planes,
        out var containerTailSteps);

    if (containerEndianness != null) {
      sw.WriteLine(
          $"{READER_}.PushContainerEndianness({CodegenFormatting.FormatEndiannessArg(containerEndianness, "this")});");
    }

    foreach (var plane in planes) {
      foreach (var preStep in plane.PreSteps) {
        BinarySchemaReaderGenerator.EmitSteps(sw, [preStep], false, "_soa_");
      }

      if (plane.MemberEndianness != null) {
        sw.WriteLine(
            $"{READER_}.PushMemberEndianness({CodegenFormatting.FormatEndiannessArg(plane.MemberEndianness, "this")});");
      }

      sw.EnterBlock($"for (var _i = 0; _i < {spanVar}.Length; ++_i)");
      BinarySchemaReaderGenerator.EmitSteps(sw, plane.CoreSteps, true, "_soa_");
      sw.ExitBlock();

      if (plane.MemberEndianness != null) {
        sw.WriteLine($"{READER_}.PopEndianness();");
      }

      foreach (var postStep in plane.PostSteps) {
        BinarySchemaReaderGenerator.EmitSteps(sw, [postStep], false, "_soa_");
      }
    }

    if (containerTailSteps.Count > 0) {
      BinarySchemaReaderGenerator.EmitSteps(sw, containerTailSteps, false, "_soa_");
    }

    if (containerEndianness != null) {
      sw.WriteLine($"{READER_}.PopEndianness();");
    }

    var hasContainerAsserts = container.AssertMethods.Any(a => a.IsValid);
    var hasReadOnlyPositions = container.Members.OfType<ISchemaValueMember>().Any(
        vm => !vm.IsSkipped && vm.IsPosition && vm.MemberType.IsReadOnly);
    var needsItemVar = hasContainerAsserts || hasReadOnlyPositions;

    sw.EnterBlock($"for (var _i = 0; _i < {spanVar}.Length; ++_i)");
    if (needsItemVar) {
      SharedCodegenHelpers.EmitReadNewObjectCreation(
          sw,
          container,
          readNew,
          "var _item = ",
          isIndexedSoa: true);
      foreach (var roPos in container.Members.OfType<ISchemaValueMember>()) {
        if (!roPos.IsSkipped && roPos.IsPosition && roPos.MemberType.IsReadOnly) {
          var cleanName = roPos.Name.TrimStart('@');
          sw.EnterBlock($"if (_posAssert_{cleanName}[_i] is {{ }} _expectedPos_{cleanName})");
          sw.WriteLine($"Asserts.Equal(_item.{roPos.Name.EscapeKeyword()}, _expectedPos_{cleanName});");
          sw.ExitBlock();
        }
      }
      ValidationCodegen.EmitContainerValidations(sw, container, "_item");
      sw.WriteLine($"{spanVar}[_i] = _item;");
    } else {
      SharedCodegenHelpers.EmitReadNewObjectCreation(
          sw,
          container,
          readNew,
          $"{spanVar}[_i] = ",
          isIndexedSoa: true);
    }
    sw.ExitBlock();
  }

  private static string FormatSoaPlaneArrayAllocation_(
      string elementTypeQualifiedName,
      string countExpr) {
    var trimmed = elementTypeQualifiedName.TrimEnd();
    if (trimmed.EndsWith("]?", StringComparison.Ordinal)) {
      trimmed = trimmed.Substring(0, trimmed.Length - 1).TrimEnd();
    }

    var rankStart = trimmed.Length;
    while (rankStart > 0 && trimmed[rankStart - 1] == ']') {
      var openIdx = trimmed.LastIndexOf('[', rankStart - 2);
      if (openIdx < 0) {
        break;
      }
      var validRank = true;
      for (var k = openIdx + 1; k < rankStart - 1; ++k) {
        if (trimmed[k] != ',' && !char.IsWhiteSpace(trimmed[k])) {
          validRank = false;
          break;
        }
      }
      if (!validRank) {
        break;
      }
      rankStart = openIdx;
    }

    var baseType = trimmed.Substring(0, rankStart);
    var trailingRanks = trimmed.Substring(rankStart);
    return $"new {baseType}[{countExpr}]{trailingRanks}";
  }

  private static void EmitWriteBody_(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      string spanVar) {
    sw.EnterBlock($"if ({spanVar}.IsEmpty)");
    sw.WriteLine("return;");
    sw.ExitBlock();

    DecomposeContainerSteps_(
        container,
        steps,
        out var containerEndianness,
        out var tagSyncSteps,
        out var planes,
        out var containerTailSteps);

    var writeCtx = new BinarySchemaWriterGenerator.WriteEmissionContext(
        IsValueType: container.IsValueType,
        EmitMemberScopes: false,
        TargetedChildMembers: new HashSet<string>(StringComparer.Ordinal),
        TargetedElementMembers: new HashSet<string>(StringComparer.Ordinal),
        ConstantFixupValues: new Dictionary<string, long>(StringComparer.Ordinal));

    var activeSpanVar = spanVar;
    if (tagSyncSteps.Count > 0) {
      if (container.IsValueType) {
        sw.WriteLine($"var _soaSynced = {spanVar}.ToArray();");
        sw.EnterBlock("for (var _i = 0; _i < _soaSynced.Length; ++_i)");
        sw.WriteLine("ref var _e = ref _soaSynced[_i];");
        foreach (var syncStep in tagSyncSteps) {
          UnionCodegen.EmitWriteTagSync(sw, syncStep.Member, syncStep.UnionMemberType, "_e");
        }
        sw.ExitBlock();
        activeSpanVar = "_soaSynced";
      } else {
        sw.EnterBlock($"for (var _i = 0; _i < {spanVar}.Length; ++_i)");
        sw.WriteLine($"var _e = {spanVar}[_i];");
        foreach (var syncStep in tagSyncSteps) {
          UnionCodegen.EmitWriteTagSync(sw, syncStep.Member, syncStep.UnionMemberType, "_e");
        }
        sw.ExitBlock();
      }
    }

    if (container.AssertMethods.Any(a => a.IsValid)) {
      sw.EnterBlock($"for (var _i = 0; _i < {activeSpanVar}.Length; ++_i)");
      if (container.IsValueType) {
        sw.WriteLine($"ref readonly var _e = ref {activeSpanVar}[_i];");
      } else {
        sw.WriteLine($"var _e = {activeSpanVar}[_i];");
      }
      ValidationCodegen.EmitContainerValidations(sw, container, "_e");
      sw.ExitBlock();
    }

    if (containerEndianness != null) {
      sw.WriteLine(
          $"{WRITER_}.PushContainerEndianness({CodegenFormatting.FormatEndiannessArg(containerEndianness, "this")});");
    }

    foreach (var plane in planes) {
      foreach (var preStep in plane.PreSteps) {
        BinarySchemaWriterGenerator.EmitSteps(sw, [preStep], WRITER_, "_e", writeCtx);
      }

      if (plane.MemberEndianness != null) {
        sw.WriteLine(
            $"{WRITER_}.PushMemberEndianness({CodegenFormatting.FormatEndiannessArg(plane.MemberEndianness, "this")});");
      }

      sw.EnterBlock($"for (var _i = 0; _i < {activeSpanVar}.Length; ++_i)");
      if (container.IsValueType) {
        sw.WriteLine($"ref readonly var _e = ref {activeSpanVar}[_i];");
      } else {
        sw.WriteLine($"var _e = {activeSpanVar}[_i];");
      }
      BinarySchemaWriterGenerator.EmitSteps(sw, plane.CoreSteps, WRITER_, "_e", writeCtx);
      sw.ExitBlock();

      if (plane.MemberEndianness != null) {
        sw.WriteLine($"{WRITER_}.PopEndianness();");
      }

      foreach (var postStep in plane.PostSteps) {
        BinarySchemaWriterGenerator.EmitSteps(sw, [postStep], WRITER_, "_e", writeCtx);
      }
    }

    if (containerTailSteps.Count > 0) {
      BinarySchemaWriterGenerator.EmitSteps(sw, containerTailSteps, WRITER_, "_e", writeCtx);
    }

    if (containerEndianness != null) {
      sw.WriteLine($"{WRITER_}.PopEndianness();");
    }
  }

  private readonly record struct SoaPlane(
      IReadOnlyList<IBinaryStep> PreSteps,
      EndiannessModel? MemberEndianness,
      IReadOnlyList<IBinaryStep> CoreSteps,
      IReadOnlyList<IBinaryStep> PostSteps);

  private static void DecomposeContainerSteps_(
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      out EndiannessModel? containerEndianness,
      out List<UnionTagSyncBinaryStep> tagSyncSteps,
      out List<SoaPlane> planes,
      out List<IBinaryStep> containerTailSteps) {
    containerEndianness = null;
    var collectedTagSyncs = new List<UnionTagSyncBinaryStep>();
    tagSyncSteps = collectedTagSyncs;
    planes = [];
    containerTailSteps = [];

    var flat = new List<IBinaryStep>();
    void UnwrapContainer(IEnumerable<IBinaryStep> source, ref EndiannessModel? endAttr) {
      foreach (var s in source) {
        if (s is UnionTagSyncBinaryStep tagSync) {
          collectedTagSyncs.Add(tagSync);
        } else if (s is ContainerEndiannessBinaryStep ce) {
          endAttr = ce.Endianness;
          UnwrapContainer(ce.Children, ref endAttr);
        } else {
          flat.Add(s);
        }
      }
    }

    UnwrapContainer(steps, ref containerEndianness);

    // Strip known container-level tail steps ([PadEnd], [AlignEnd] on container).
    if (container.AlignEnd != null &&
        flat.Count > 0 &&
        flat[flat.Count - 1] is AlignEndBinaryStep tailAlign) {
      containerTailSteps.Insert(0, tailAlign);
      flat.RemoveAt(flat.Count - 1);
    }
    if (container.PadEnd > 0 &&
        flat.Count > 0 &&
        flat[flat.Count - 1] is PadEndBinaryStep tailPad) {
      containerTailSteps.Insert(0, tailPad);
      flat.RemoveAt(flat.Count - 1);
    }

    // Group steps into member planes, hoisting MemberEndianness and unconditional Align/Pad wrappers.
    var idx = 0;
    while (idx < flat.Count) {
      var preSteps = new List<IBinaryStep>();
      while (idx < flat.Count &&
             flat[idx] is AlignStartBinaryStep or PadStartBinaryStep) {
        preSteps.Add(flat[idx++]);
      }

      if (idx >= flat.Count) {
        break;
      }

      EndiannessModel? memberEndianness = null;
      var coreSteps = new List<IBinaryStep>();
      var postSteps = new List<IBinaryStep>();

      var cur = flat[idx++];
      if (cur is MemberEndiannessBinaryStep me) {
        memberEndianness = me.Endianness;
        var meInner = UnwrapTracking(me.Children);
        var j = 0;
        while (j < meInner.Count &&
               meInner[j] is AlignStartBinaryStep or PadStartBinaryStep) {
          preSteps.Add(meInner[j++]);
        }
        var end = meInner.Count;
        while (end > j &&
               meInner[end - 1] is AlignEndBinaryStep or PadEndBinaryStep) {
          --end;
        }
        for (var k = j; k < end; ++k) {
          coreSteps.Add(meInner[k]);
        }
        for (var k = end; k < meInner.Count; ++k) {
          postSteps.Add(meInner[k]);
        }
      } else {
        coreSteps.AddRange(UnwrapTracking([cur]));
        // Consume any trailing core steps emitted for the same member before next member/post-align.
        while (idx < flat.Count &&
               flat[idx] is MemberTrackingBinaryStep or MemberBinaryStep
                   or ValidateMemberBinaryStep or NullableGuardBinaryStep
                   or WriteSequenceImmediateLengthBinaryStep
                   or AssignParentBinaryStep or IfBinarySteps) {
          // If coreSteps already contains a terminal value step, break to start next plane.
          if (ContainsTerminalMemberStep_(coreSteps)) {
            break;
          }
          coreSteps.AddRange(UnwrapTracking([flat[idx++]]));
        }
        while (idx < flat.Count &&
               flat[idx] is PadEndBinaryStep or AlignEndBinaryStep) {
          postSteps.Add(flat[idx++]);
        }
      }

      planes.Add(new SoaPlane(preSteps, memberEndianness, coreSteps, postSteps));
    }
  }

  private static IBinaryStep UnwrapTrackingSingle(IBinaryStep step)
    => step is MemberTrackingBinaryStep mt && mt.Children.Count == 1
        ? mt.Children[0]
        : step;

  private static IReadOnlyList<IBinaryStep> UnwrapTracking(IReadOnlyList<IBinaryStep> steps) {
    var result = new List<IBinaryStep>(steps.Count);
    foreach (var s in steps) {
      if (s is MemberTrackingBinaryStep mt) {
        result.AddRange(mt.Children);
      } else {
        result.Add(s);
      }
    }
    return result;
  }

  private static bool ContainsTerminalMemberStep_(IReadOnlyList<IBinaryStep> steps) {
    foreach (var s in steps) {
      switch (s) {
        case MemberBinaryStep:
        case ValidateMemberBinaryStep:
        case IfBinarySteps:
        case MemberEndiannessBinaryStep:
          return true;
        case IGroupBinaryStep grp when ContainsTerminalMemberStep_(grp.Children):
          return true;
      }
    }
    return false;
  }
}
