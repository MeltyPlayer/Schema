using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using schema.util.streams;


namespace schema.binary;

public interface ITopLevelBinaryWriter : IBinaryWriter, IDisposable {
  void CompleteAndCopyTo(Stream stream);
  void CompleteAndCopyTo(ISizedWritableStream stream);

  Task CompleteAndCopyToAsync(Stream stream);
  Task CompleteAndCopyToAsync(Stream stream, CancellationToken cancellationToken);
  Task CompleteAndCopyToAsync(ISizedWritableStream stream);
  Task CompleteAndCopyToAsync(ISizedWritableStream stream, CancellationToken cancellationToken);
}