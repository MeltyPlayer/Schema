using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using schema.util.generators;
using schema.util.text;


namespace schema.binary.text;

internal sealed class BinarySchemaFileGenerator {
  private readonly BinarySchemaOffsetsGenerator offsetsImpl_ = new();
  private readonly BinarySchemaReaderGenerator readerImpl_ = new();
  private readonly BinarySchemaWriterGenerator writerImpl_ = new();
  private readonly BinarySchemaChunksGenerator chunksImpl_ = new();

  public string Generate(IBinarySchemaContainer container) {
    var dependencies = new HashSet<string>(StringComparer.Ordinal);
    if (container.NeedsRead) {
      this.readerImpl_.CollectUsings(container, dependencies);
    }

    if (container.NeedsWrite) {
      this.writerImpl_.CollectUsings(container, dependencies);
    }

    var emitChunks =
        BinarySchemaChunksGenerator.CanEmitInterfaceAndMembers(container.Chunks);
    if (emitChunks) {
      this.chunksImpl_.CollectUsings(container, dependencies);
    }

    var declarationHeader = container.Type.DeclarationHeader;
    if (emitChunks &&
        container.Chunks is {
            HasExplicitGenericIChunks: false,
        } chunksModel) {
      declarationHeader =
          $"{declarationHeader} : IChunks<{chunksModel.TagQualifiedName}, {chunksModel.ValueBaseQualifiedName}>";
    }

    return GenerateWrapped(
        container.Type,
        dependencies,
        sw => {
          this.offsetsImpl_.WriteRemarks(sw, container, out var containerSize);
          sw.EnterBlock(declarationHeader);

          var wroteBody = false;
          if (containerSize != null) {
            BinarySchemaOffsetsGenerator.WriteSizeConst(sw, containerSize.Value);
            wroteBody = true;
          }

          if (emitChunks) {
            if (wroteBody) {
              sw.WriteLine("");
            }

            this.chunksImpl_.WriteBody(sw, container);
            wroteBody = true;
          }

          if (container.NeedsRead) {
            if (container.ReadNewModel is not {
                    UsesReadNewConstruction: false,
                    NeedsInstanceRead: false,
                }) {
              if (wroteBody) {
                sw.WriteLine("");
              }

              this.readerImpl_.WriteBody(sw, container);
              wroteBody = true;
            }

            if (container.ReadNewModel is { NeedsStaticReadNewWrapper: true }) {
              if (wroteBody) {
                sw.WriteLine("");
              }

              this.readerImpl_.WriteMutableReadNewWrapper(sw, container);
              wroteBody = true;
            }
          }

          if (container.NeedsWrite) {
            if (wroteBody) {
              sw.WriteLine("");
            }

            this.writerImpl_.WriteBody(sw, container);
          }

          sw.ExitBlock();
        });
  }

  internal static string GenerateWrapped(
      TypeDeclarationModel type,
      IEnumerable<string> dependencies,
      Action<ISourceWriter> writeTypeDeclaration) {
    var sb = new StringBuilder();
    using var sw = new SourceWriter(new StringWriter(sb));

    var sorted = new List<string>(dependencies);
    if (sorted.Count > 0) {
      sorted.Sort(StringComparer.Ordinal);
      foreach (var dependency in sorted) {
        sw.WriteLine($"using {dependency};");
      }

      sw.WriteLine("");
    }

    sw.WriteNamespaceAndParentTypeBlocks(
        type,
        () => writeTypeDeclaration(sw));

    return sb.ToString();
  }
}

