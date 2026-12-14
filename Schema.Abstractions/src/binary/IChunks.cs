using System;
using System.Collections.Generic;

namespace schema.binary;

/// <summary>
///   Non-generic contract implemented by ordered <see cref="attributes.ChunksAttribute"/> containers
///   for inspecting and managing chunk order and metadata.
/// </summary>
public interface IChunks {
  Type ChunkTagType { get; }
  Type ChunkValueType { get; }
  IReadOnlyList<ChunkMemberDescriptor> ChunkDescriptors { get; }
  IReadOnlyList<ChunkEntry<object, object>> Chunks { get; }
  void AddChunk(object tag, object value);
  void AddChunks(IEnumerable<ChunkEntry<object, object>> chunks);
  void RemoveChunkAt(int index);
  void MoveChunk(int oldIndex, int newIndex);
  void ClearChunks();
}

/// <summary>
///   Typed contract automatically implemented by ordered <see cref="attributes.ChunksAttribute"/> containers.
/// </summary>
public interface IChunks<TTag, TValueBase> : IChunks {
  new IReadOnlyList<ChunkEntry<TTag, TValueBase>> Chunks { get; }
  void AddChunk(TTag tag, TValueBase value);
  void AddChunks(IEnumerable<ChunkEntry<TTag, TValueBase>> chunks);
}

