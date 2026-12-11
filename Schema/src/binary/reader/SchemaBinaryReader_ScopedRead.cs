using System;

using schema.util.asserts;


namespace schema.binary;

public partial class SchemaBinaryReader {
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
