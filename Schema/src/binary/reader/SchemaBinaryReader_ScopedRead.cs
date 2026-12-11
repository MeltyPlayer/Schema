using System;
using System.IO;

using schema.util.asserts;
using schema.util.streams;


namespace schema.binary;

public partial class SchemaBinaryReader {
  public void ScopedRead(Stream transformedStream, Action scopedRead) {
    if (transformedStream == null) {
      throw new ArgumentNullException(nameof(transformedStream));
    }

    MemoryStream? bufferedCopy = null;
    ISeekableReadableStream subStream;
    if (transformedStream.CanSeek) {
      subStream = new ReadableStream(transformedStream, leaveOpen: true);
    } else {
      bufferedCopy = new MemoryStream();
      transformedStream.CopyTo(bufferedCopy);
      bufferedCopy.Position = 0;
      subStream = new ReadableStream(bufferedCopy, leaveOpen: true);
    }

    var prevBaseStream = this.bufferedStream_.BaseStream;
    var prevPositionManager = this.positionManagerImpl_;
    try {
      this.bufferedStream_.BaseStream = subStream;
      this.positionManagerImpl_ = new StreamPositionManager(subStream);
      scopedRead();
    } finally {
      this.bufferedStream_.BaseStream = prevBaseStream;
      this.positionManagerImpl_ = prevPositionManager;
      subStream.Dispose();
      bufferedCopy?.Dispose();
    }
  }

  public T ScopedRead<T>(Stream transformedStream, Func<T> scopedRead) {
    T value = default!;
    this.ScopedRead(transformedStream, () => { value = scopedRead(); });
    return value;
  }

  public void ScopedRead(long len, Action scopedRead) {
    var baseOffset = this.Position;
    this.ScopedReadAt(baseOffset, len, scopedRead);
    this.Position = baseOffset + len;
  }

  public T ScopedRead<T>(long len, Func<T> scopedRead) {
    T value = default;
    this.ScopedRead(len, () => { value = scopedRead(); });
    return value!;
  }

  public void ScopedReadAt(long position, long len, Action scopedRead) {
    var tempPos = this.Position;
    var pmi = this.positionManagerImpl_;
    var pushed = false;

    try {
      this.MaybeAssertAlreadyAtPosition_(position);
      this.Position = position;

      pmi.PushScopedRead(pmi.BaseOffset + position, len);
      pushed = true;
      scopedRead();
    } finally {
      if (pushed) {
        pmi.PopScopedRead();
      }
      this.Position = tempPos;
    }
  }

  public void ScopedReadAt(long position, Action scopedRead) {
    var tempPos = this.Position;
    try {
      this.Position = position;
      scopedRead();
    } finally {
      this.Position = tempPos;
    }
  }


  public T ScopedReadAt<T>(long position, long len, Func<T> scopedRead) {
    T value = default;

    this.ScopedReadAt(
        position,
        len,
        () => { value = scopedRead(); });

    return value!;
  }

  public T ScopedReadAt<T>(long position, Func<T> scopedRead) {
    T value = default;

    this.ScopedReadAt(
        position,
        () => { value = scopedRead(); });

    return value!;
  }

  private void MaybeAssertAlreadyAtPosition_(long position) {
    if (this.AssertAlreadyAtOffset) {
      if (this.Position != position) {
        Asserts.Fail(
            $"Expected position to already be {position}, but was {this.Position}");
      }
    }
  }
}
