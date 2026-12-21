using System.Collections.Generic;
using System.Linq;

using schema.binary.steps;
using schema.util.text;


namespace schema.binary.codegen;

public class BinarySchemaOffsetsGenerator {
  public const string SCHEMA_SIZE_NAME = BinarySchemaConstants.SCHEMA_SIZE_NAME;

  public string Generate(IBinarySchemaContainer container) {
    var type = container.Type;
    return BinarySchemaFileGenerator.GenerateWrapped(
        type,
        [],
        sw => {
          var steps = container.ToBinarySteps();
          this.WriteRemarks(sw, container, steps, out var containerSize);

          if (containerSize == null) {
            sw.WriteLine($"{type.DeclarationHeader};");
          } else {
            sw.EnterBlock(type.DeclarationHeader);
            WriteSizeConst(sw, containerSize.Value);
            sw.ExitBlock();
          }
        });
  }

  internal void WriteRemarks(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      out int? containerSize)
    => this.WriteRemarks(sw, container, container.ToBinarySteps(), out containerSize);

  internal void WriteRemarks(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      schema.util.generators.EquatableArray<IBinaryStep> steps,
      out int? containerSize) {
    sw.WriteLine("/// <remarks>");

    var layout = steps.BuildLayoutSpec();
    containerSize = layout.ContainerSize;

    if (containerSize == null) {
      sw.WriteLine(
          $"///   Size: variable (min 0x{layout.MinSize:X} / {SchemaRemarksFormatting.FormatBytesWord(layout.MinSize)})<br/>");
    } else {
      sw.WriteLine(
          $"///   Size: 0x{containerSize.Value:X} ({SchemaRemarksFormatting.FormatBytesWord(containerSize.Value)})<br/>");
    }

    if (container.Endianness is { } endianness) {
      var endText = endianness.Kind switch {
          EndiannessBindingKind.BOM => $"BOM (0x{endianness.BigEndianBom:X4})",
          EndiannessBindingKind.DYNAMIC_MEMBER =>
              SchemaRemarksFormatting.Escape(endianness.DynamicMemberPath ?? ""),
          _ => endianness.StaticEndianness.ToString(),
      };
      sw.WriteLine($"///   Endianness: {endText}<br/>");
    }

    if (container.HasBasePositionScope) {
      sw.WriteLine("///   BasePositionScope<br/>");
    }

    if (!string.IsNullOrEmpty(container.ChildOfParentTypeName)) {
      var escapedParent = SchemaRemarksFormatting.Escape(
          container.ChildOfParentTypeName!);
      sw.WriteLine($"///   Child of: {escapedParent}<br/>");
    }

    var allProvides = new List<string>();
    foreach (var provide in container.ContainerProvides) {
      if (!string.IsNullOrEmpty(provide.ExportedTypeQualifiedName)) {
        allProvides.Add(
            SchemaRemarksFormatting.FormatShortTypeName(
                provide.ExportedTypeQualifiedName!));
      } else {
        allProvides.Add(
            SchemaRemarksFormatting.FormatShortTypeName(container.Type.Name));
      }
    }
    foreach (var member in container.Members) {
      if (member is ISchemaProvideMember { Provides.Count: > 0 } provideMember) {
        foreach (var p in provideMember.Provides) {
          var name = !string.IsNullOrEmpty(p.ExportedTypeQualifiedName)
              ? SchemaRemarksFormatting.FormatShortTypeName(p.ExportedTypeQualifiedName!)
              : provideMember.Name;
          allProvides.Add(name);
        }
      } else if (member is ISchemaValueMember { IsSkipped: true, Provides.Count: > 0 } skipped) {
        foreach (var p in skipped.Provides) {
          var name = !string.IsNullOrEmpty(p.ExportedTypeQualifiedName)
              ? SchemaRemarksFormatting.FormatShortTypeName(p.ExportedTypeQualifiedName!)
              : skipped.Name;
          allProvides.Add(name);
        }
      }
    }
    if (allProvides.Count > 0) {
      sw.WriteLine(
          $"///   Provides: {SchemaRemarksFormatting.Escape(string.Join(", ", allProvides.Distinct()))}<br/>");
    }

    if (container.InjectedMembers.Count > 0) {
      var injects = string.Join(
          ", ",
          container.InjectedMembers.Select(
              m => $"{SchemaRemarksFormatting.FormatShortTypeName(m.QualifiedTypeName)} {m.Name}"));
      sw.WriteLine(
          $"///   Injects: {SchemaRemarksFormatting.Escape(injects)}<br/>");
    }

    var emitQueues = container.EmitDeferred
                              .Concat(container.Members.SelectMany(m => m.EmitDeferredBefore))
                              .Select(e => e.DeferredKey)
                              .Where(q => !q.IsEmpty)
                              .Select(q => q.FormatForDisplay())
                              .Distinct()
                              .ToArray();
    if (emitQueues.Length > 0) {
      var formattedQueues = string.Join(", ", emitQueues);
      sw.WriteLine(
          $"///   Emits queues: {SchemaRemarksFormatting.Escape(formattedQueues)}<br/>");
    }

    sw.WriteLine("///<br/>");

    if (layout.StepOffsets.Count == 0) {
      sw.WriteLine("///   Offsets: (none)<br/>");
    } else {
      sw.WriteLine("///   Offsets:<br/>");
      foreach (var memberOffset in layout.StepOffsets) {
        var escapedOffset = SchemaRemarksFormatting.Escape(
            BinarySchemaRemarksFormatter.FormatStepOffset(memberOffset));
        sw.WriteLine($"///     - {escapedOffset}<br/>");
      }
    }

    if (layout.OutOfLineEntries.Count > 0) {
      sw.WriteLine("///<br/>");
      sw.WriteLine("///   Out-of-line:<br/>");
      foreach (var outOfLine in layout.OutOfLineEntries) {
        var escapedOut = SchemaRemarksFormatting.Escape(
            BinarySchemaRemarksFormatter.FormatOutOfLineEntry(outOfLine));
        sw.WriteLine($"///     - {escapedOut}<br/>");
      }
    }

    sw.WriteLine("/// </remarks>");
  }

  internal static void WriteSizeConst(ISourceWriter sw, int containerSize)
    => sw.WriteLine(
        $"public const int {SCHEMA_SIZE_NAME} = 0x{containerSize:X};");
}
