using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;


namespace build.memory;

public partial class PointerResolverBuildTests {
  public sealed class BankedResolver : ISchemaPointerResolver<uint> {
    private readonly Dictionary<uint, byte[]> banks_ = new();
    public int OpenCount { get; private set; }
    public int DisposeCount { get; private set; }

    public BankedResolver AddBank(uint bankId, byte[] data) {
      this.banks_[bankId] = data;
      return this;
    }

    public bool TryOpenReaderAt(uint address, out IBinaryReader? reader) {
      ++this.OpenCount;
      var bankId = (address >> 24) & 0xFF;
      var offset = address & 0x00FFFFFF;
      if (!this.banks_.TryGetValue(bankId, out var bank) ||
          offset > bank.Length) {
        reader = null;
        return false;
      }

      var stream = new TrackingStream(bank, offset, () => ++this.DisposeCount);
      reader = new SchemaBinaryReader(stream, Endianness.BigEndian);
      return true;
    }
  }

  private sealed class TrackingStream : MemoryStream {
    private readonly Action onDispose_;
    private bool disposed_;

    public TrackingStream(byte[] buffer, uint offset, Action onDispose)
        : base(buffer, writable: false) {
      this.onDispose_ = onDispose;
      this.Position = offset;
    }

    protected override void Dispose(bool disposing) {
      if (!this.disposed_) {
        this.disposed_ = true;
        this.onDispose_();
      }
      base.Dispose(disposing);
    }
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  public partial class SegmentPayload : IBinaryConvertible {
    [Magic("VTX!")]
    public int Value { get; set; }
  }

  [BinarySchema]
  public partial class DisplayListRoot : IBinaryDeserializable {
    [Ignore]
    [ProvideToContext(typeof(ISchemaPointerResolver<uint>))]
    public ISchemaPointerResolver<uint> Resolver { get; set; } = null!;

    public DisplayListHeader Header { get; set; } = new();
  }

  [BinarySchema]
  [Endianness(Endianness.BigEndian)]
  public partial class DisplayListHeader : IBinaryDeserializable {
    [InjectFromContext]
    public ISchemaPointerResolver<uint> Resolver { get; set; } = null!;

    public uint SinglePtr { get; set; }

    [RAtPointer(nameof(SinglePtr), Resolver = nameof(Resolver))]
    public SegmentPayload Single { get; set; } = new();

    public uint NullOrMissingPtr { get; set; }

    [RAtPointerOrNull(nameof(NullOrMissingPtr), 0, Resolver = nameof(Resolver))]
    public SegmentPayload? Optional { get; set; }

    [ElementCount(2)]
    public uint[] ParallelPtrs { get; set; } = [];

    [RAtPointer(nameof(ParallelPtrs), Resolver = nameof(Resolver))]
    [ElementCount(2)]
    public SegmentPayload[] ParallelItems { get; set; } = [];

    [RPointersToElementsOrNull(typeof(uint), 0, Resolver = nameof(Resolver))]
    [UntilSentinel(uint.MaxValue)]
    public List<SegmentPayload?> SentinelList { get; } = [];

    [RPointersToElements(typeof(uint), Resolver = nameof(Resolver))]
    [ElementCount(2)]
    public SegmentPayload[] FixedPtrs { get; set; } = [];

    public uint AfterAllPointers { get; set; }
  }

  [Test]
  public void TestSegmentedResolverReadAndDisposal() {
    var bank1 = new byte[16];
    System.Text.Encoding.ASCII.GetBytes("VTX!").CopyTo(bank1, 0);
    BitConverter.TryWriteBytes(bank1.AsSpan(4, 4), System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(111));
    System.Text.Encoding.ASCII.GetBytes("VTX!").CopyTo(bank1, 8);
    BitConverter.TryWriteBytes(bank1.AsSpan(12, 4), System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(222));

    var bank2 = new byte[8];
    System.Text.Encoding.ASCII.GetBytes("VTX!").CopyTo(bank2, 0);
    BitConverter.TryWriteBytes(bank2.AsSpan(4, 4), System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(333));

    var resolver = new BankedResolver()
        .AddBank(1, bank1)
        .AddBank(2, bank2);

    var ms = new MemoryStream();
    var bw = new SchemaBinaryWriter(Endianness.BigEndian);
    bw.WriteUInt32(0x01000000); // SinglePtr -> bank1[0]
    bw.WriteUInt32(0x00000000); // NullOrMissingPtr == 0 -> short-circuits before resolver
    bw.WriteUInt32(0x01000008); // Parallel[0] -> bank1[8]
    bw.WriteUInt32(0x02000000); // Parallel[1] -> bank2[0]
    bw.WriteUInt32(0x01000000); // Sentinel[0] -> bank1[0]
    bw.WriteUInt32(0x00000000); // Sentinel[1] -> null
    bw.WriteUInt32(0x02000000); // Sentinel[2] -> bank2[0]
    bw.WriteUInt32(uint.MaxValue); // sentinel end
    bw.WriteUInt32(0x01000008); // FixedPtrs[0] -> bank1[8]
    bw.WriteUInt32(0x02000000); // FixedPtrs[1] -> bank2[0]
    bw.WriteUInt32(0xCAFEBABE); // AfterAllPointers
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;

    using var br = new SchemaBinaryReader(ms, Endianness.BigEndian);
    var root = new DisplayListRoot { Resolver = resolver };
    root.Read(br);
    var header = root.Header;

    Assert.AreEqual(111, header.Single.Value);
    Assert.IsNull(header.Optional);
    Assert.AreEqual(new[] { 222, 333 }, header.ParallelItems.Select(x => x.Value).ToArray());
    Assert.AreEqual(3, header.SentinelList.Count);
    Assert.AreEqual(111, header.SentinelList[0]!.Value);
    Assert.IsNull(header.SentinelList[1]);
    Assert.AreEqual(333, header.SentinelList[2]!.Value);
    Assert.AreEqual(new[] { 222, 333 }, header.FixedPtrs.Select(x => x.Value).ToArray());
    Assert.AreEqual(0xCAFEBABEu, header.AfterAllPointers);

    // Single (1) + Parallel (2) + Sentinel non-null (2) + FixedPtrs (2) = 7 opens and 7 disposes!
    Assert.AreEqual(7, resolver.OpenCount);
    Assert.AreEqual(7, resolver.DisposeCount);
  }

  [Test]
  public void TestResolverDisposesReaderWhenInnerReadThrows() {
    var badBank = new byte[8];
    System.Text.Encoding.ASCII.GetBytes("BAD!").CopyTo(badBank, 0);
    var resolver = new BankedResolver().AddBank(1, badBank);

    var ms = new MemoryStream();
    var bw = new SchemaBinaryWriter(Endianness.BigEndian);
    bw.WriteUInt32(0x01000000);
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;

    using var br = new SchemaBinaryReader(ms, Endianness.BigEndian);
    var root = new DisplayListRoot { Resolver = resolver };
    Assert.Catch<Exception>(() => root.Read(br));
    Assert.AreEqual(1, resolver.OpenCount);
    Assert.AreEqual(1, resolver.DisposeCount);
  }
}
