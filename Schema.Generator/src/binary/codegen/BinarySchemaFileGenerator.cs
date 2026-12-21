using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

using schema.binary.analysis;
using schema.binary.steps;
using schema.binary.codegen.emitters;
using schema.util.generators;
using schema.util.text;


namespace schema.binary.codegen;

public sealed class BinarySchemaFileGenerator {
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

    if (StructOfArraysCodegen.ShouldEmitHelpers(container)) {
      dependencies.Add("System");
      dependencies.Add("schema.binary");
      if (container.ReadNewModel is { UsesReadNewConstruction: true }) {
        dependencies.Add("schema.util.sequences");
      }
      if (container.AssertMethods.Any(a => a.IsValid)) {
        if (container.NeedsRead) {
          dependencies.Add("schema.util.asserts");
        }
      }
    }

    var emitChunks =
        BinarySchemaChunksGenerator.CanEmitInterfaceAndMembers(container.Chunks);
    if (emitChunks) {
      this.chunksImpl_.CollectUsings(container, dependencies);
    }

    var steps = container.ToBinarySteps();
    var constantFixups = ConstantFixupResolver.ComputeConstantFixups(container, steps);
    SpanFastPathClassifier.EvaluateContainer(
        container,
        steps,
        constantFixups,
        out var eligibleSpanRead,
        out var eligibleSpanWrite);

    if (eligibleSpanRead || eligibleSpanWrite) {
      foreach (var member in container.Members) {
        if (member is ISchemaValueMember { MemberType: ISequenceMemberType }) {
          dependencies.Add("schema.util.sequences");
          break;
        }
      }
    }

    var declarationHeader = container.Type.DeclarationHeader;
    if (emitChunks &&
        container.Chunks is {
            HasExplicitGenericIChunks: false,
        } chunksModel) {
      declarationHeader =
          $"{declarationHeader} : IChunks<{chunksModel.TagQualifiedName}, {chunksModel.ValueBaseQualifiedName}>";
    }

    var spanInterfaceSuffix = "";
    if (eligibleSpanRead || eligibleSpanWrite) {
      BinarySchemaSpanGenerator.AppendInterfaceImplementations(
          ref spanInterfaceSuffix,
          container,
          eligibleSpanRead,
          eligibleSpanWrite);
    }

    return GenerateWrapped(
        container.Type,
        dependencies,
        sw => {
          this.offsetsImpl_.WriteRemarks(sw, container, steps, out var containerSize);
          if (!string.IsNullOrEmpty(spanInterfaceSuffix)) {
            sw.WriteLine("#if NET8_0_OR_GREATER");
            sw.WriteLine($"{container.Type.DeclarationHeader}{spanInterfaceSuffix};");
            sw.WriteLine("#endif");
          }
          sw.EnterBlock(declarationHeader);

          var wroteBody = false;
          if (containerSize != null) {
            BinarySchemaOffsetsGenerator.WriteSizeConst(sw, containerSize.Value);
            wroteBody = true;
          }

          if (EmitStaticHelpers_(sw, container, wroteBody)) {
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

              this.readerImpl_.WriteBody(sw, container, steps, eligibleSpanRead);
              wroteBody = true;
            }

            if (container.ReadNewModel is { NeedsStaticReadNewWrapper: true }) {
              if (wroteBody) {
                sw.WriteLine("");
              }

              this.readerImpl_.WriteMutableReadNewWrapper(sw, container, eligibleSpanRead);
              wroteBody = true;
            }
          }

          if (container.NeedsWrite) {
            if (wroteBody) {
              sw.WriteLine("");
            }

            this.writerImpl_.WriteBody(sw, container, steps, constantFixups);
            wroteBody = true;
          }

          if (StructOfArraysCodegen.EmitHelpers(sw, container, steps, wroteBody)) {
            wroteBody = true;
          }

          if (eligibleSpanRead || eligibleSpanWrite) {
            if (wroteBody) {
              sw.WriteLine("");
            }

            sw.WriteLine("#if NET8_0_OR_GREATER");
            BinarySchemaSpanGenerator.EmitSpanMembers(
                sw,
                container,
                steps,
                containerSize,
                eligibleSpanRead,
                eligibleSpanWrite,
                constantFixups);
            sw.WriteLine("#endif");
          }

          sw.ExitBlock();
        });
  }

  private static bool EmitStaticHelpers_(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      bool wroteBodyBefore) {
    var wroteAny = false;
    var needsAnyRw = container.NeedsRead || container.NeedsWrite;
    if (!needsAnyRw) {
      return false;
    }

    void EnsureGap() {
      if (!wroteAny && wroteBodyBefore) {
        sw.WriteLine("");
      }
      wroteAny = true;
    }

    if (container.Transform is {
            IsValid: true,
            InstantiationKind: StatelessInstantiationKind.STATIC_SINGLETON,
            SingletonFieldName: { } containerTxField
        } containerTx) {
      EnsureGap();
      sw.WriteLine(
          $"private static readonly {containerTx.TransformQualifiedName} {containerTxField} = new();");
    }

    foreach (var member in container.Members) {
      if (member is not ISchemaValueMember { IsSkipped: false } vm) {
        continue;
      }

      if (vm.Transform is {
              IsValid: true,
              InstantiationKind: StatelessInstantiationKind.STATIC_SINGLETON,
              SingletonFieldName: { } memberTxField
          } memberTx) {
        EnsureGap();
        sw.WriteLine(
            $"private static readonly {memberTx.TransformQualifiedName} {memberTxField} = new();");
      }

      var mt = vm.MemberType is IGenericMemberType g ? g.ConstraintType : vm.MemberType;
      if (mt is IConverterMemberType {
              IsConverterValid: true,
              InstantiationKind: StatelessInstantiationKind.STATIC_SINGLETON,
              SingletonFieldName: { } convField
          } conv) {
        EnsureGap();
        sw.WriteLine(
            $"private static readonly {conv.ConverterQualifiedName} {convField} = new();");
      }

      if (container.NeedsWrite &&
          mt is IIntegerMemberType {
              Checksum: {
                  HasInvalidCompute: false,
                  HasInvalidTarget: false,
                  ReturnsLong: false,
              } checksum
          }) {
        EnsureGap();
        var helperName = $"__SchemaChecksum_{vm.Name.TrimStart('@')}";
        var staticPrefix = checksum.IsComputeStatic ? "static " : "";
        var callTarget = checksum.IsComputeStatic
            ? checksum.ComputeMethodName
            : $"this.{checksum.ComputeMethodName}";
        sw.WriteLine(
            $"private {staticPrefix}long {helperName}(ReadOnlySpan<byte> _bytes) => (long) {callTarget}(_bytes);");
      }
    }

    return wroteAny;
  }

  internal static string GenerateWrapped(
      TypeDeclarationModel type,
      IEnumerable<string> dependencies,
      Action<ISourceWriter> writeTypeDeclaration) {
    var sb = new StringBuilder(4096);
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

