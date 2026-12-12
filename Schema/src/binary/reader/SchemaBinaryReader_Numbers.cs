using System;
using System.Runtime.CompilerServices;

using CommunityToolkit.HighPerformance;

using schema.util.streams;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertByte(byte expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadByte());


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  byte IDataReader.ReadByte() => this.ReadByte();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  byte IReadableStream.ReadByte() => this.ReadByte();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public byte ReadByte() {
    this.AssertCanReadBytes_(sizeof(byte));
    return this.bufferedStream_.ReadByte();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public byte[] ReadBytes(long count) {
    this.AssertCanReadElements_(count, sizeof(byte));
    var newArray = new byte[count];
    this.ReadBytes(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadBytes(Span<byte> dst) => this.ReadIntoBuffer(dst);


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSByte(sbyte expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadSByte());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public sbyte ReadSByte() => (sbyte) this.ReadByte();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public sbyte[] ReadSBytes(long count) {
    this.AssertCanReadElements_(count, sizeof(sbyte));
    var newArray = new sbyte[count];
    this.ReadSBytes(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSBytes(Span<sbyte> dst) => this.ReadBytes(dst.AsBytes());


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertInt16(short expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public short ReadInt16() {
    this.AssertCanReadBytes_(sizeof(short));
    return this.bufferedStream_.Read<short>();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public short[] ReadInt16s(long count) {
    this.AssertCanReadElements_(count, sizeof(short));
    var newArray = new short[count];
    this.ReadInt16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadInt16s(Span<short> dst) {
    this.AssertCanReadBytes_((long) dst.Length * sizeof(short));
    this.bufferedStream_.FillBufferAndReverse(dst);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUInt16(ushort expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt16());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ushort ReadUInt16() {
    this.AssertCanReadBytes_(sizeof(ushort));
    return this.bufferedStream_.Read<ushort>();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ushort[] ReadUInt16s(long count) {
    this.AssertCanReadElements_(count, sizeof(ushort));
    var newArray = new ushort[count];
    this.ReadUInt16s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUInt16s(Span<ushort> dst) {
    this.AssertCanReadBytes_((long) dst.Length * sizeof(ushort));
    this.bufferedStream_.FillBufferAndReverse(dst);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertInt32(int expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt32());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int ReadInt32() {
    this.AssertCanReadBytes_(sizeof(int));
    return this.bufferedStream_.Read<int>();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public int[] ReadInt32s(long count) {
    this.AssertCanReadElements_(count, sizeof(int));
    var newArray = new int[count];
    this.ReadInt32s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadInt32s(Span<int> dst) {
    this.AssertCanReadBytes_((long) dst.Length * sizeof(int));
    this.bufferedStream_.FillBufferAndReverse(dst);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUInt32(uint expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt32());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint ReadUInt32() {
    this.AssertCanReadBytes_(sizeof(uint));
    return this.bufferedStream_.Read<uint>();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint[] ReadUInt32s(long count) {
    this.AssertCanReadElements_(count, sizeof(uint));
    var newArray = new uint[count];
    this.ReadUInt32s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUInt32s(Span<uint> dst) {
    this.AssertCanReadBytes_((long) dst.Length * sizeof(uint));
    this.bufferedStream_.FillBufferAndReverse(dst);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertInt64(long expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadInt64());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long ReadInt64() {
    this.AssertCanReadBytes_(sizeof(long));
    return this.bufferedStream_.Read<long>();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long[] ReadInt64s(long count) {
    this.AssertCanReadElements_(count, sizeof(long));
    var newArray = new long[count];
    this.ReadInt64s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadInt64s(Span<long> dst) {
    this.AssertCanReadBytes_((long) dst.Length * sizeof(long));
    this.bufferedStream_.FillBufferAndReverse(dst);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertUInt64(ulong expectedValue)
    => SchemaBinaryReader.Assert_(expectedValue, this.ReadUInt64());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ulong ReadUInt64() {
    this.AssertCanReadBytes_(sizeof(ulong));
    return this.bufferedStream_.Read<ulong>();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ulong[] ReadUInt64s(long count) {
    this.AssertCanReadElements_(count, sizeof(ulong));
    var newArray = new ulong[count];
    this.ReadUInt64s(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadUInt64s(Span<ulong> dst) {
    this.AssertCanReadBytes_((long) dst.Length * sizeof(ulong));
    this.bufferedStream_.FillBufferAndReverse(dst);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertSingle(float expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadSingle());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float ReadSingle() {
    this.AssertCanReadBytes_(sizeof(float));
    return this.bufferedStream_.Read<float>();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public float[] ReadSingles(long count) {
    this.AssertCanReadElements_(count, sizeof(float));
    var newArray = new float[count];
    this.ReadSingles(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadSingles(Span<float> dst) {
    this.AssertCanReadBytes_((long) dst.Length * sizeof(float));
    this.bufferedStream_.FillBufferAndReverse(dst);
  }


  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertDouble(double expectedValue)
    => SchemaBinaryReader.AssertAlmost_(expectedValue, this.ReadDouble());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public double ReadDouble() {
    this.AssertCanReadBytes_(sizeof(double));
    return this.bufferedStream_.Read<double>();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public double[] ReadDoubles(long count) {
    this.AssertCanReadElements_(count, sizeof(double));
    var newArray = new double[count];
    this.ReadDoubles(newArray);
    return newArray;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReadDoubles(Span<double> dst) {
    this.AssertCanReadBytes_((long) dst.Length * sizeof(double));
    this.bufferedStream_.FillBufferAndReverse(dst);
  }
}