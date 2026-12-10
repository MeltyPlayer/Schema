using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using schema.binary.io;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushSectionScope(string sectionName)
    => this.context_.PushSectionScope(sectionName);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetSectionStartPosition(string sectionName)
    => this.context_.GetSectionStartPosition(sectionName);

  public void AddToSection(string sectionName, Action<IBinaryWriter> write) {
    var frame = ((DelayedContentOutputStream) this.impl_).PeekEndiannessFrame();
    this.context_.AddToSection(sectionName, write, frame);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AddToSection(string sectionName, Action write)
    => this.AddToSection(sectionName, _ => write());

  public void PopAndEmitSectionScope(string sectionName) {
    var delayedStream = (DelayedContentOutputStream) this.impl_;
    this.context_.PopAndEmitSectionScope(
        sectionName,
        this,
        delayedStream.PushEndiannessFrame,
        delayedStream.PopEndianness);
  }
}

