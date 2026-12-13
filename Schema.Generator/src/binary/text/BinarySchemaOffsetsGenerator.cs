using schema.binary.steps;
using schema.util.text;


namespace schema.binary.text;

public class BinarySchemaOffsetsGenerator {
  public const string SCHEMA_SIZE_NAME = "SCHEMA_SIZE";

  public string Generate(IBinarySchemaContainer container) {
    var type = container.Type;
    return BinarySchemaFileGenerator.GenerateWrapped(
        type,
        [],
        sw => {
          this.WriteRemarks(sw, container, out var containerSize);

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
      out int? containerSize) {
    sw.WriteLine("/// <remarks>");

    container.ToBinarySteps()
             .TryToGetMemberOffsetsAndContainerSize(
                 out var memberOffsets,
                 out containerSize);
    if (containerSize == null) {
      sw.WriteLine("///   Size: (indeterminate)<br/>");
    } else {
      sw.WriteLine($"///   Size: 0x{containerSize.Value:X}<br/>");
    }

    sw.WriteLine("///<br/>");

    if (memberOffsets.Count == 0) {
      sw.WriteLine("///   Offsets: (none)<br/>");
    } else {
      sw.WriteLine("///   Offsets:<br/>");
      foreach (var memberOffset in memberOffsets) {
        var escapedOffset = System.Security.SecurityElement.Escape(
            memberOffset.ToString()) ?? "";
        sw.WriteLine($"///     - {escapedOffset}<br/>");
      }
    }

    sw.WriteLine("/// </remarks>");
  }

  internal static void WriteSizeConst(ISourceWriter sw, int containerSize)
    => sw.WriteLine(
        $"public const int {SCHEMA_SIZE_NAME} = 0x{containerSize:X};");
}