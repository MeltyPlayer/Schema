using System.Collections.Generic;
using System.Linq;

using schema.binary.attributes;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.text;

internal sealed class BinarySchemaChunksGenerator {
  public void CollectUsings(
      IBinarySchemaContainer container,
      ISet<string> dependencies) {
    dependencies.Add("System");
    dependencies.Add("System.Collections.Generic");
    dependencies.Add("schema.binary");
  }

  public static bool CanEmitInterfaceAndMembers(ChunksModel? chunks)
    => chunks is {
        ImplementsIChunks: true,
        HasInvalidTagType: false,
        HasInvalidValueType: false,
        HasInaccessibleValueType: false,
        HasDuplicateIChunksInterfaces: false,
        HasIChunksTagMismatch: false,
        HasMultipleChunkDefaults: false,
    };

  public void WriteBody(
      ISourceWriter sw,
      IBinarySchemaContainer container) {
    var chunks = container.Chunks;
    if (!CanEmitInterfaceAndMembers(chunks) || chunks == null) {
      return;
    }

    var tagType = chunks.TagQualifiedName;
    var valType = chunks.ValueBaseQualifiedName;
    var validEntries = chunks.Chunks
                             .Where(c => (c.IsDefault || c.IsTagValid) &&
                                         c.IsSupportedMemberType &&
                                         !c.HasCombinedCaseAndDefault &&
                                         !c.HasDefaultWithoutSizeType &&
                                         !c.HasChunkEntryOnChunkCase &&
                                         !c.HasInvalidChunkEntryTagType &&
                                         !c.HasDisallowedByteArrayWithoutSize &&
                                         !c.HasNonPartialOrSetterInOrderedMode &&
                                         !c.HasNonReadOnlyListInOrderedMode &&
                                         !c.HasChunksNameCollision &&
                                         !c.HasIncompatibleValueBase)
                             .ToList();
    var caseEntries = validEntries.Where(c => !c.IsDefault).ToList();
    var defaultEntry = validEntries.FirstOrDefault(c => c.IsDefault);

    sw.WriteLine("#pragma warning disable CS8669");

    // 1. Static chunk descriptors (used by non-generic IChunks UI metadata).
    sw.EnterBlock("private static readonly ChunkMemberDescriptor[] __schemaChunkDescriptors =");
    foreach (var entry in validEntries) {
      var isRepeatableStr = entry.IsRepeatableList ? "true" : "false";
      var tagExpr = entry.IsDefault ? "null" : entry.TagLiteral;
      var isDefaultStr = entry.IsDefault ? "true" : "false";
      sw.WriteLine(
          $"new ChunkMemberDescriptor({CodegenFormatting.FormatStringLiteral(entry.MemberName)}, {tagExpr}, typeof({entry.NonNullableElementQualifiedName}), {isRepeatableStr}, {isDefaultStr}),");
    }
    sw.ExitBlock(";");
    sw.WriteLine("");

    // 2. Canonical ordered backing list & struct helpers.
    if (container.IsValueType) {
      sw.WriteLine("#pragma warning disable CS8618");
      sw.WriteLine(
          $"private List<ChunkEntry<{tagType}, {valType}>> __schemaChunks;");
      sw.WriteLine(
          $"private List<ChunkEntry<{tagType}, {valType}>> GetSchemaChunks_() => this.__schemaChunks ??= new();");
    } else {
      sw.WriteLine(
          $"private readonly List<ChunkEntry<{tagType}, {valType}>> __schemaChunks = new();");
      sw.WriteLine(
          $"private ChunkEntryObjectList<{tagType}, {valType}> __schemaObjectChunks = null!;");
      sw.WriteLine(
          $"private List<ChunkEntry<{tagType}, {valType}>> GetSchemaChunks_() => this.__schemaChunks;");
    }

    // 3. Per-member backing fields & partial property implementations.
    foreach (var entry in validEntries) {
      var cleanName = entry.MemberName.TrimStart('@');
      var propName = entry.MemberName.EscapeKeyword();
      var elemType = entry.NonNullableElementQualifiedName;
      var propType = entry.DeclaredPropertyTypeQualifiedName;

      if (entry.IsRepeatableList) {
        if (container.IsValueType) {
          sw.WriteLine($"private List<{elemType}> _chunk_{cleanName};");
          sw.WriteLine(
              $"private List<{elemType}> GetChunkList_{cleanName}_() => this._chunk_{cleanName} ??= new();");
          sw.WriteLine(
              $"{entry.MemberAccessibility} partial {propType} {propName} => this._chunk_{cleanName} ?? (IReadOnlyList<{elemType}>) Array.Empty<{elemType}>();");
        } else {
          sw.WriteLine($"private readonly List<{elemType}> _chunk_{cleanName} = new();");
          sw.WriteLine(
              $"private List<{elemType}> GetChunkList_{cleanName}_() => this._chunk_{cleanName};");
          sw.WriteLine(
              $"{entry.MemberAccessibility} partial {propType} {propName} => this._chunk_{cleanName};");
        }
      } else {
        sw.WriteLine($"private {propType} _chunk_{cleanName};");
        if (entry.IsDefault) {
          sw.WriteLine($"private bool _hasChunk_{cleanName};");
          sw.WriteLine($"private {tagType} _chunkTag_{cleanName} = default!;");
        }
        sw.WriteLine(
            $"{entry.MemberAccessibility} partial {propType} {propName} => this._chunk_{cleanName};");
      }
    }
    if (container.IsValueType) {
      sw.WriteLine("#pragma warning restore CS8618");
    }

    sw.WriteLine("");

    // 4. Typed Chunks property & explicit non-generic IChunks UI implementation.
    if (container.IsValueType) {
      sw.WriteLine(
          $"public IReadOnlyList<ChunkEntry<{tagType}, {valType}>> Chunks => this.__schemaChunks ?? (IReadOnlyList<ChunkEntry<{tagType}, {valType}>>) Array.Empty<ChunkEntry<{tagType}, {valType}>>();");
    } else {
      sw.WriteLine(
          $"public IReadOnlyList<ChunkEntry<{tagType}, {valType}>> Chunks => this.__schemaChunks;");
    }

    sw.WriteLine($"Type IChunks.ChunkTagType => typeof({tagType});");
    sw.WriteLine($"Type IChunks.ChunkValueType => typeof({valType});");
    sw.WriteLine(
        "IReadOnlyList<ChunkMemberDescriptor> IChunks.ChunkDescriptors => __schemaChunkDescriptors;");
    if (container.IsValueType) {
      sw.WriteLine(
          $"IReadOnlyList<ChunkEntry<object, object>> IChunks.Chunks => new ChunkEntryObjectList<{tagType}, {valType}>(this.Chunks);");
    } else {
      sw.WriteLine(
          $"IReadOnlyList<ChunkEntry<object, object>> IChunks.Chunks => this.__schemaObjectChunks ??= new(this.__schemaChunks);");
    }

    sw.EnterBlock("private void AddUntypedChunk_(object tag, object value)");
    sw.WriteLine("if (tag is null) throw new ArgumentNullException(nameof(tag));");
    sw.WriteLine("if (value is null) throw new ArgumentNullException(nameof(value));");
    sw.WriteLine($"if (tag is not {tagType} _typedTag)");
    sw.WriteLine(
        $"  throw new ArgumentException($\"Expected chunk tag of type '{tagType}', got '{{tag.GetType()}}'.\", nameof(tag));");
    sw.WriteLine($"if (value is not {valType} _typedValue)");
    sw.WriteLine(
        $"  throw new ArgumentException($\"Expected chunk value of type '{valType}', got '{{value.GetType()}}'.\", nameof(value));");
    sw.WriteLine("this.AddChunk(_typedTag, _typedValue);");
    sw.ExitBlock();

    sw.WriteLine("void IChunks.AddChunk(object tag, object value) => this.AddUntypedChunk_(tag, value);");

    sw.EnterBlock("void IChunks.AddChunks(IEnumerable<ChunkEntry<object, object>> chunks)");
    sw.WriteLine("if (chunks is null) throw new ArgumentNullException(nameof(chunks));");
    sw.EnterBlock("foreach (var _entry in chunks)");
    sw.WriteLine("this.AddUntypedChunk_(_entry.Tag, _entry.Value);");
    sw.ExitBlock();
    sw.ExitBlock();

    // 5. Per-member mutators: Set<Singleton>(T?) and Add<Repeatable>(T).
    void EmitRejectReservedOrCaseTag(string tagParamName) {
      if (chunks.TagKind == SwitchTagKind.STRING) {
        sw.WriteLine(
            $"if ({tagParamName} is null) throw new ArgumentNullException(nameof({tagParamName}));");
      }
      if (chunks.EndTagLiteral is { } endLit) {
        sw.EnterBlock(
            $"if (EqualityComparer<{tagType}>.Default.Equals({tagParamName}, {endLit}))");
        sw.WriteLine(
            $"throw new ArgumentException(\"Cannot use reserved EndTag with [ChunkDefault].\", nameof({tagParamName}));");
        sw.ExitBlock();
      }
      if (caseEntries.Count > 0) {
        sw.EnterBlock($"switch ({tagParamName})");
        foreach (var caseEntry in caseEntries) {
          sw.WriteLine($"case {caseEntry.TagLiteral}:");
        }
        sw.WriteLine(
            $"  throw new ArgumentException($\"Tag '{{{tagParamName}}}' belongs to a declared [ChunkCase] member.\", nameof({tagParamName}));");
        sw.ExitBlock();
      }
    }

    foreach (var entry in validEntries) {
      var cleanName = entry.MemberName.TrimStart('@');
      var elemType = entry.NonNullableElementQualifiedName;
      var propType = entry.DeclaredPropertyTypeQualifiedName;

      sw.WriteLine("");
      if (entry.IsDefault) {
        if (entry.IsRepeatableList) {
          sw.EnterBlock(
              $"{entry.MemberAccessibility} void Add{cleanName}({tagType} tag, {elemType} value)");
          EmitRejectReservedOrCaseTag("tag");
          if (!entry.IsElementStruct) {
            sw.WriteLine("if (value is null) throw new ArgumentNullException(nameof(value));");
          }
          sw.WriteLine($"this.GetChunkList_{cleanName}_().Add(value);");
          sw.WriteLine(
              $"this.GetSchemaChunks_().Add(new ChunkEntry<{tagType}, {valType}>(tag, value));");
          sw.ExitBlock();

          if (entry.IsChunkEntryByteArray) {
            sw.WriteLine("");
            sw.WriteLine(
                $"{entry.MemberAccessibility} void Add{cleanName}({elemType} entry) => this.Add{cleanName}(entry.Tag, entry);");
            sw.WriteLine(
                $"{entry.MemberAccessibility} void Add{cleanName}({tagType} tag, byte[] bytes) => this.Add{cleanName}(tag, new {elemType}(tag, bytes));");
          }
        } else {
          sw.EnterBlock($"{entry.MemberAccessibility} void Clear{cleanName}()");
          sw.WriteLine("var _chunks = this.GetSchemaChunks_();");
          sw.EnterBlock($"if (this._hasChunk_{cleanName})");
          sw.EnterBlock("for (var _i = 0; _i < _chunks.Count; ++_i)");
          sw.EnterBlock(
              $"if (EqualityComparer<{tagType}>.Default.Equals(_chunks[_i].Tag, this._chunkTag_{cleanName}))");
          sw.WriteLine("_chunks.RemoveAt(_i);");
          sw.WriteLine("break;");
          sw.ExitBlock();
          sw.ExitBlock();
          sw.WriteLine($"this._chunk_{cleanName} = null;");
          sw.WriteLine($"this._hasChunk_{cleanName} = false;");
          sw.WriteLine($"this._chunkTag_{cleanName} = default!;");
          sw.ExitBlock();
          sw.ExitBlock();

          sw.WriteLine("");
          sw.EnterBlock(
              $"{entry.MemberAccessibility} void Set{cleanName}({tagType} tag, {propType} value)");
          EmitRejectReservedOrCaseTag("tag");
          sw.EnterBlock("if (value is null)");
          sw.WriteLine($"this.Clear{cleanName}();");
          sw.WriteLine("return;");
          sw.ExitBlock();
          var nonNullExpr = entry.IsElementStruct ? "value.Value" : "value";
          sw.WriteLine($"var _nonNull = {nonNullExpr};");
          sw.WriteLine("var _chunks = this.GetSchemaChunks_();");
          sw.EnterBlock($"if (this._hasChunk_{cleanName})");
          sw.EnterBlock("for (var _i = 0; _i < _chunks.Count; ++_i)");
          sw.EnterBlock(
              $"if (EqualityComparer<{tagType}>.Default.Equals(_chunks[_i].Tag, this._chunkTag_{cleanName}))");
          sw.WriteLine($"_chunks[_i] = new ChunkEntry<{tagType}, {valType}>(tag, _nonNull);");
          sw.WriteLine("break;");
          sw.ExitBlock();
          sw.ExitBlock();
          sw.WriteLine($"this._chunk_{cleanName} = value;");
          sw.WriteLine($"this._chunkTag_{cleanName} = tag;");
          sw.WriteLine("return;");
          sw.ExitBlock();
          sw.WriteLine($"this._chunk_{cleanName} = value;");
          sw.WriteLine($"this._hasChunk_{cleanName} = true;");
          sw.WriteLine($"this._chunkTag_{cleanName} = tag;");
          sw.WriteLine(
              $"_chunks.Add(new ChunkEntry<{tagType}, {valType}>(tag, _nonNull));");
          sw.ExitBlock();
        }
      } else if (entry.IsRepeatableList) {
        sw.EnterBlock($"{entry.MemberAccessibility} void Add{cleanName}({elemType} value)");
        if (!entry.IsElementStruct) {
          sw.WriteLine("if (value is null) throw new ArgumentNullException(nameof(value));");
        }
        sw.WriteLine($"this.GetChunkList_{cleanName}_().Add(value);");
        sw.WriteLine(
            $"this.GetSchemaChunks_().Add(new ChunkEntry<{tagType}, {valType}>({entry.TagLiteral}, value));");
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"{entry.MemberAccessibility} void Set{cleanName}({propType} value)");
        sw.WriteLine("var _chunks = this.GetSchemaChunks_();");
        sw.EnterBlock("if (value is null)");
        sw.EnterBlock($"if (this._chunk_{cleanName} is not null)");
        sw.EnterBlock("for (var _i = 0; _i < _chunks.Count; ++_i)");
        sw.EnterBlock(
            $"if (EqualityComparer<{tagType}>.Default.Equals(_chunks[_i].Tag, {entry.TagLiteral}))");
        sw.WriteLine("_chunks.RemoveAt(_i);");
        sw.WriteLine("break;");
        sw.ExitBlock();
        sw.ExitBlock();
        sw.WriteLine($"this._chunk_{cleanName} = null;");
        sw.ExitBlock();
        sw.WriteLine("return;");
        sw.ExitBlock();

        var nonNullExpr = entry.IsElementStruct ? "value.Value" : "value";
        sw.WriteLine($"var _nonNull = {nonNullExpr};");
        sw.EnterBlock($"if (this._chunk_{cleanName} is not null)");
        sw.EnterBlock("for (var _i = 0; _i < _chunks.Count; ++_i)");
        sw.EnterBlock(
            $"if (EqualityComparer<{tagType}>.Default.Equals(_chunks[_i].Tag, {entry.TagLiteral}))");
        sw.WriteLine(
            $"_chunks[_i] = new ChunkEntry<{tagType}, {valType}>({entry.TagLiteral}, _nonNull);");
        sw.WriteLine("break;");
        sw.ExitBlock();
        sw.ExitBlock();
        sw.WriteLine($"this._chunk_{cleanName} = value;");
        sw.WriteLine("return;");
        sw.ExitBlock();

        sw.WriteLine($"this._chunk_{cleanName} = value;");
        sw.WriteLine(
            $"_chunks.Add(new ChunkEntry<{tagType}, {valType}>({entry.TagLiteral}, _nonNull));");
        sw.ExitBlock();
      }
    }

    // 6. Convenience 1-arg AddChunk(T) for uniquely mapped payload types.
    foreach (var group in validEntries.GroupBy(e => e.NonNullableElementQualifiedName)) {
      if (group.Count() != 1) {
        continue;
      }

      var uniqueEntry = group.First();
      if (uniqueEntry.IsDefault && !uniqueEntry.IsChunkEntryByteArray) {
        continue;
      }

      var cleanName = uniqueEntry.MemberName.TrimStart('@');
      var elemType = uniqueEntry.NonNullableElementQualifiedName;
      sw.WriteLine("");
      if (uniqueEntry.IsDefault) {
        var mutator = uniqueEntry.IsRepeatableList ? $"Add{cleanName}" : $"Set{cleanName}";
        sw.WriteLine(
            $"{uniqueEntry.MemberAccessibility} void AddChunk({elemType} entry) => this.{mutator}(entry.Tag, entry);");
      } else {
        var mutator = uniqueEntry.IsRepeatableList ? $"Add{cleanName}" : $"Set{cleanName}";
        sw.WriteLine(
            $"{uniqueEntry.MemberAccessibility} void AddChunk({elemType} value) => this.{mutator}(value);");
      }
    }

    // 7. Typed 2-arg AddChunk(TTag, TValueBase).
    sw.WriteLine("");
    sw.EnterBlock($"public void AddChunk({tagType} tag, {valType} value)");
    if (chunks.TagKind == SwitchTagKind.STRING) {
      sw.WriteLine("if (tag is null) throw new ArgumentNullException(nameof(tag));");
    }
    sw.WriteLine("if (value is null) throw new ArgumentNullException(nameof(value));");
    if (chunks.EndTagLiteral is { } endTagLit) {
      sw.EnterBlock(
          $"if (EqualityComparer<{tagType}>.Default.Equals(tag, {endTagLit}))");
      sw.WriteLine(
          "throw new ArgumentException(\"Cannot add chunk with reserved EndTag.\", nameof(tag));");
      sw.ExitBlock();
    }

    sw.EnterBlock("switch (tag)");
    foreach (var entry in caseEntries) {
      var cleanName = entry.MemberName.TrimStart('@');
      var elemType = entry.NonNullableElementQualifiedName;
      var mutator = entry.IsRepeatableList ? $"Add{cleanName}" : $"Set{cleanName}";
      sw.EnterBlock($"case {entry.TagLiteral}:");
      sw.EnterBlock($"if (value is not {elemType} _typed)");
      sw.WriteLine(
          $"throw new ArgumentException($\"Chunk tag '{{tag}}' expects value of type '{elemType}', got '{{value.GetType()}}'.\", nameof(value));");
      sw.ExitBlock();
      sw.WriteLine($"this.{mutator}(_typed);");
      sw.WriteLine("break;");
      sw.ExitBlock();
    }
    sw.EnterBlock("default:");
    if (defaultEntry != null) {
      var cleanName = defaultEntry.MemberName.TrimStart('@');
      var elemType = defaultEntry.NonNullableElementQualifiedName;
      var mutator = defaultEntry.IsRepeatableList ? $"Add{cleanName}" : $"Set{cleanName}";
      sw.EnterBlock($"if (value is not {elemType} _typed)");
      sw.WriteLine(
          $"throw new ArgumentException($\"Default chunk tag '{{tag}}' expects value of type '{elemType}', got '{{value.GetType()}}'.\", nameof(value));");
      sw.ExitBlock();
      sw.WriteLine($"this.{mutator}(tag, _typed);");
      sw.WriteLine("break;");
    } else {
      sw.WriteLine(
          "throw new ArgumentOutOfRangeException(nameof(tag), tag, \"Unsupported chunk tag.\");");
    }
    sw.ExitBlock();
    sw.ExitBlock();
    sw.ExitBlock();

    // 8. AddChunks(IEnumerable<ChunkEntry<TTag, TValueBase>>).
    sw.WriteLine("");
    sw.EnterBlock($"public void AddChunks(IEnumerable<ChunkEntry<{tagType}, {valType}>> chunks)");
    sw.WriteLine("if (chunks is null) throw new ArgumentNullException(nameof(chunks));");
    sw.EnterBlock("foreach (var _entry in chunks)");
    sw.WriteLine("this.AddChunk(_entry.Tag, _entry.Value);");
    sw.ExitBlock();
    sw.ExitBlock();

    // 9. RemoveChunkAt(int index).
    sw.WriteLine("");
    sw.EnterBlock("public void RemoveChunkAt(int index)");
    sw.WriteLine("var _chunks = this.GetSchemaChunks_();");
    sw.EnterBlock("if ((uint) index >= (uint) _chunks.Count)");
    sw.WriteLine("throw new ArgumentOutOfRangeException(nameof(index));");
    sw.ExitBlock();
    sw.WriteLine("var _removedTag = _chunks[index].Tag;");
    if (caseEntries.Any(e => e.IsRepeatableList)) {
      sw.WriteLine("var _sameTagOrdinal = 0;");
      sw.EnterBlock("for (var _i = 0; _i < index; ++_i)");
      sw.EnterBlock(
          $"if (EqualityComparer<{tagType}>.Default.Equals(_chunks[_i].Tag, _removedTag))");
      sw.WriteLine("++_sameTagOrdinal;");
      sw.ExitBlock();
      sw.ExitBlock();
    }
    if (defaultEntry is { IsRepeatableList: true }) {
      sw.WriteLine("var _defaultOrdinal = 0;");
      sw.EnterBlock("for (var _i = 0; _i < index; ++_i)");
      if (caseEntries.Count > 0) {
        sw.EnterBlock("switch (_chunks[_i].Tag)");
        foreach (var caseEntry in caseEntries) {
          sw.WriteLine($"case {caseEntry.TagLiteral}:");
        }
        sw.WriteLine("  break;");
        sw.WriteLine("default: ++_defaultOrdinal; break;");
        sw.ExitBlock();
      } else {
        sw.WriteLine("++_defaultOrdinal;");
      }
      sw.ExitBlock();
    }
    sw.WriteLine("_chunks.RemoveAt(index);");
    sw.EnterBlock("switch (_removedTag)");
    foreach (var entry in caseEntries) {
      var cleanName = entry.MemberName.TrimStart('@');
      sw.EnterBlock($"case {entry.TagLiteral}:");
      if (entry.IsRepeatableList) {
        sw.WriteLine($"this.GetChunkList_{cleanName}_().RemoveAt(_sameTagOrdinal);");
      } else {
        sw.WriteLine($"this._chunk_{cleanName} = null;");
      }
      sw.WriteLine("break;");
      sw.ExitBlock();
    }
    if (defaultEntry != null) {
      var cleanName = defaultEntry.MemberName.TrimStart('@');
      sw.EnterBlock("default:");
      if (defaultEntry.IsRepeatableList) {
        sw.WriteLine($"this.GetChunkList_{cleanName}_().RemoveAt(_defaultOrdinal);");
      } else {
        sw.WriteLine($"this._chunk_{cleanName} = null;");
        sw.WriteLine($"this._hasChunk_{cleanName} = false;");
        sw.WriteLine($"this._chunkTag_{cleanName} = default!;");
      }
      sw.WriteLine("break;");
      sw.ExitBlock();
    }
    sw.ExitBlock();
    sw.ExitBlock();

    // 10. MoveChunk(int oldIndex, int newIndex).
    sw.WriteLine("");
    sw.EnterBlock("public void MoveChunk(int oldIndex, int newIndex)");
    sw.WriteLine("var _chunks = this.GetSchemaChunks_();");
    sw.EnterBlock("if ((uint) oldIndex >= (uint) _chunks.Count)");
    sw.WriteLine("throw new ArgumentOutOfRangeException(nameof(oldIndex));");
    sw.ExitBlock();
    sw.EnterBlock("if ((uint) newIndex >= (uint) _chunks.Count)");
    sw.WriteLine("throw new ArgumentOutOfRangeException(nameof(newIndex));");
    sw.ExitBlock();
    sw.EnterBlock("if (oldIndex == newIndex)");
    sw.WriteLine("return;");
    sw.ExitBlock();
    sw.WriteLine("var _moved = _chunks[oldIndex];");
    sw.WriteLine("_chunks.RemoveAt(oldIndex);");
    sw.WriteLine("_chunks.Insert(newIndex, _moved);");
    if (validEntries.Any(e => e.IsRepeatableList)) {
      sw.EnterBlock("switch (_moved.Tag)");
      foreach (var entry in caseEntries) {
        if (!entry.IsRepeatableList) {
          continue;
        }
        var cleanName = entry.MemberName.TrimStart('@');
        var elemType = entry.NonNullableElementQualifiedName;
        sw.EnterBlock($"case {entry.TagLiteral}:");
        sw.WriteLine($"var _list = this.GetChunkList_{cleanName}_();");
        sw.WriteLine("_list.Clear();");
        sw.EnterBlock("foreach (var _e in _chunks)");
        sw.EnterBlock(
            $"if (EqualityComparer<{tagType}>.Default.Equals(_e.Tag, {entry.TagLiteral}))");
        sw.WriteLine($"_list.Add(({elemType}) _e.Value!);");
        sw.ExitBlock();
        sw.ExitBlock();
        sw.WriteLine("break;");
        sw.ExitBlock();
      }
      if (defaultEntry is { IsRepeatableList: true }) {
        var cleanName = defaultEntry.MemberName.TrimStart('@');
        var elemType = defaultEntry.NonNullableElementQualifiedName;
        sw.EnterBlock("default:");
        sw.WriteLine($"var _list = this.GetChunkList_{cleanName}_();");
        sw.WriteLine("_list.Clear();");
        sw.EnterBlock("foreach (var _e in _chunks)");
        if (caseEntries.Count > 0) {
          sw.EnterBlock("switch (_e.Tag)");
          foreach (var caseEntry in caseEntries) {
            sw.WriteLine($"case {caseEntry.TagLiteral}:");
          }
          sw.WriteLine("  break;");
          sw.WriteLine($"default: _list.Add(({elemType}) _e.Value!); break;");
          sw.ExitBlock();
        } else {
          sw.WriteLine($"_list.Add(({elemType}) _e.Value!);");
        }
        sw.ExitBlock();
        sw.WriteLine("break;");
        sw.ExitBlock();
      }
      sw.ExitBlock();
    }
    sw.ExitBlock();

    // 11. ClearChunks().
    sw.WriteLine("");
    sw.EnterBlock("public void ClearChunks()");
    sw.WriteLine("this.__schemaChunks?.Clear();");
    foreach (var entry in validEntries) {
      var cleanName = entry.MemberName.TrimStart('@');
      if (entry.IsRepeatableList) {
        sw.WriteLine($"this._chunk_{cleanName}?.Clear();");
      } else {
        sw.WriteLine($"this._chunk_{cleanName} = null;");
        if (entry.IsDefault) {
          sw.WriteLine($"this._hasChunk_{cleanName} = false;");
          sw.WriteLine($"this._chunkTag_{cleanName} = default!;");
        }
      }
    }
    sw.ExitBlock();
    sw.WriteLine("#pragma warning restore CS8669");
  }
}
