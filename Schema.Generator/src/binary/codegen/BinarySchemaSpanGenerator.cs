using System;
using System.Collections.Generic;

using schema.binary.parser;
using schema.binary.steps;
using schema.util.generators;
using schema.util.text;


namespace schema.binary.codegen;

internal static partial class BinarySchemaSpanGenerator {
  public static void EmitSpanMembers(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      int? containerSize,
      bool eligibleRead,
      bool eligibleWrite,
      IReadOnlyDictionary<string, long> constantFixups) {
    if (!eligibleRead && !eligibleWrite) {
      return;
    }

    var typeName = container.Type.FullTypeKey;

    if (eligibleRead) {
      if (container.ReadNewModel is { UsesReadNewConstruction: true } readNew) {
        EmitReadNewFast_(sw, container, steps, readNew);
      } else {
        EmitMutableReadFast_(sw, container, steps);
        if (container.ReadNewModel is { NeedsStaticReadNewWrapper: true }) {
          sw.WriteLine("");
          sw.EnterBlock(
              $"public static bool TryReadFast(ref SchemaSpanReader sr, out {typeName} value)");
          sw.WriteLine($"var _v = new {typeName}();");
          sw.EnterBlock("if (!_v.TryReadFast(ref sr))");
          sw.WriteLine("value = default!;");
          sw.WriteLine("return false;");
          sw.ExitBlock();
          sw.WriteLine("value = _v;");
          sw.WriteLine("return true;");
          sw.ExitBlock();
        }
      }
    }

    if (eligibleWrite) {
      if (eligibleRead) {
        sw.WriteLine("");
      }

      var sizeExpr = containerSize != null &&
                     !ContainsAlignmentStep_(steps) &&
                     !ContainsVariableWriteSizeStep_(steps)
          ? $"{containerSize.Value}"
          : "null";
      var writeNewPrefix = container.BaseHidesSpanWrite ? "new " : "";
      sw.WriteLine($"public {writeNewPrefix}int? FastStaticByteSize => {sizeExpr};");
      sw.WriteLine("");
      EmitWriteFast_(sw, container, steps, constantFixups);
    }
  }

  private static bool ContainsVariableWriteSizeStep_(IReadOnlyList<IBinaryStep> steps) {
    foreach (var step in steps) {
      switch (step) {
        case MemberBinaryStep { Member: ISchemaValueMember { IsSkipped: false, IsPosition: false } vm }:
          if (vm.If == null &&
              vm.MemberType is IContainerMemberType { IsNullable: true } or IKnownStructMemberType { IsNullable: true }) {
            return true;
          }
          break;
        case IfBinarySteps ifStep:
          if (ContainsVariableWriteSizeStep_(ifStep.TrueChildren) ||
              ContainsVariableWriteSizeStep_(ifStep.FalseChildren)) {
            return true;
          }
          break;
        case IGroupBinaryStep g:
          if (ContainsVariableWriteSizeStep_(g.Children)) {
            return true;
          }
          break;
      }
    }
    return false;
  }

  private static bool ContainsAlignmentStep_(IReadOnlyList<IBinaryStep> steps) {
    foreach (var step in steps) {
      switch (step) {
        case AlignStartBinaryStep or AlignEndBinaryStep:
          return true;
        case IfBinarySteps ifStep:
          if (ContainsAlignmentStep_(ifStep.TrueChildren) ||
              ContainsAlignmentStep_(ifStep.FalseChildren)) {
            return true;
          }
          break;
        case IGroupBinaryStep g:
          if (ContainsAlignmentStep_(g.Children)) {
            return true;
          }
          break;
      }
    }
    return false;
  }

  public static void AppendInterfaceImplementations(
      ref string declarationHeader,
      IBinarySchemaContainer container,
      bool eligibleRead,
      bool eligibleWrite) {
    var ifaces = new List<string>(3);
    if (eligibleRead) {
      if (container.ReadNewModel is not { UsesReadNewConstruction: true }) {
        ifaces.Add("ISchemaSpanFastMutableReadable");
      }
      if (container.ReadNewModel is { UsesReadNewConstruction: true } or { NeedsStaticReadNewWrapper: true }) {
        ifaces.Add($"ISchemaSpanFastReadable<{container.Type.FullTypeKey}>");
      }
    }
    if (eligibleWrite) {
      ifaces.Add("ISchemaSpanFastWritable");
    }

    if (ifaces.Count > 0) {
      declarationHeader = $"{declarationHeader} : {string.Join(", ", ifaces)}";
    }
  }

  private readonly record struct ScalarRunItem(
      ISchemaValueMember Member,
      SchemaPrimitiveType WirePrimitiveType,
      IPrimitiveMemberType MemberType,
      int ByteSize,
      int OffsetInRun,
      long? ConstantFixupValue = null);

  private static bool TryGetFixedScalarByteSize_(
      IMemberType mt,
      out SchemaPrimitiveType wireType,
      out IPrimitiveMemberType? primMt,
      out int byteSize) {
    wireType = default;
    primMt = mt as IPrimitiveMemberType;
    byteSize = 0;
    if (primMt == null) {
      return false;
    }

    if (primMt.PrimitiveType is SchemaPrimitiveType.Boolean or SchemaPrimitiveType.Enum) {
      wireType = primMt.UseAltFormat
          ? primMt.AltFormat.AsPrimitiveType()
          : SchemaPrimitiveType.Byte;
    } else {
      wireType = primMt.PrimitiveType;
    }

    byteSize = wireType switch {
        SchemaPrimitiveType.Byte or SchemaPrimitiveType.SByte => 1,
        SchemaPrimitiveType.Int16 or SchemaPrimitiveType.UInt16 => 2,
        SchemaPrimitiveType.Int32 or SchemaPrimitiveType.UInt32 or SchemaPrimitiveType.Single => 4,
        SchemaPrimitiveType.Int64 or SchemaPrimitiveType.UInt64 or SchemaPrimitiveType.Double => 8,
        _ => 0,
    };
    return byteSize > 0;
  }

  private static string GetReverseExpr_(Endianness? staticEndian, bool isReader) {
    if (staticEndian is { } fe) {
      return fe == Endianness.BigEndian
          ? "BitConverter.IsLittleEndian"
          : "!BitConverter.IsLittleEndian";
    }
    return isReader
        ? "sr.IsOppositeEndiannessOfSystem"
        : "sw.IsOppositeEndiannessOfSystem";
  }

  private static string GetSpanReadMethodName_(SchemaPrimitiveType wireType)
    => wireType switch {
        SchemaPrimitiveType.Byte   => "ReadByte",
        SchemaPrimitiveType.SByte  => "ReadSByte",
        SchemaPrimitiveType.Int16  => "ReadInt16",
        SchemaPrimitiveType.UInt16 => "ReadUInt16",
        SchemaPrimitiveType.Int32  => "ReadInt32",
        SchemaPrimitiveType.UInt32 => "ReadUInt32",
        SchemaPrimitiveType.Int64  => "ReadInt64",
        SchemaPrimitiveType.UInt64 => "ReadUInt64",
        SchemaPrimitiveType.Single => "ReadSingle",
        SchemaPrimitiveType.Double => "ReadDouble",
        _                          => throw new ArgumentOutOfRangeException(nameof(wireType)),
    };

  private static string GetSpanWriteMethodName_(SchemaPrimitiveType wireType)
    => wireType switch {
        SchemaPrimitiveType.Byte   => "WriteByte",
        SchemaPrimitiveType.SByte  => "WriteSByte",
        SchemaPrimitiveType.Int16  => "WriteInt16",
        SchemaPrimitiveType.UInt16 => "WriteUInt16",
        SchemaPrimitiveType.Int32  => "WriteInt32",
        SchemaPrimitiveType.UInt32 => "WriteUInt32",
        SchemaPrimitiveType.Int64  => "WriteInt64",
        SchemaPrimitiveType.UInt64 => "WriteUInt64",
        SchemaPrimitiveType.Single => "WriteSingle",
        SchemaPrimitiveType.Double => "WriteDouble",
        _                          => throw new ArgumentOutOfRangeException(nameof(wireType)),
    };

  private static void EmitFailReturn_(ISourceWriter sw, string targetPrefix) {
    if (targetPrefix == "_m_") {
      sw.WriteLine("value = default!;");
    }
    sw.WriteLine("return false;");
  }
}
