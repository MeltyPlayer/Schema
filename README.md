# Schema

![GitHub](https://img.shields.io/github/license/MeltyPlayer/Schema)
[![Nuget](https://img.shields.io/nuget/v/schema)](https://www.nuget.org/packages/schema)
![Nuget](https://img.shields.io/nuget/dt/schema)
![Unit tests](https://github.com/MeltyPlayer/Schema/actions/workflows/dotnet.yml/badge.svg)
[![Coverage Status](https://coveralls.io/repos/github/MeltyPlayer/Schema/badge.svg?service=github)](https://coveralls.io/repos/github/MeltyPlayer/Schema/badge.svg?service=github)

## Contents

- [Overview](#overview)
- [Credits](#credits)
- [Usage](#usage)
  - [Implementing binary schema classes](#implementing-binary-schema-classes)
  - [How to use a binary schema class](#how-to-use-a-binary-schema-class)
  - [Immutable records, `{ get; init; }`, & `ReadNew`](#immutable-records--get-init---readnew)
- [Quick-Reference Attribute Table](#quick-reference-attribute-table)
- [Supported Attributes](#supported-attributes)
  - [Numbers, Matrices, & Enums](#numbers-matrices--enums)
  - [Strings](#strings)
  - [Elements & Sequences](#elements--sequences)
  - [Alignment, Padding, & Fixed Frames](#alignment-padding--fixed-frames)
  - [Endianness](#endianness)
  - [Expectations & Ignore](#expectations--ignore)
  - [Conditionals](#conditionals)
  - [Discriminated Unions & Chunk Loops](#discriminated-unions--chunk-loops)
  - [Bit Fields](#bit-fields)
  - [Pointers, Scopes, & Deferred Blocks](#pointers-scopes--deferred-blocks)
  - [Parent, Context, & Index](#parent-context--index)
  - [Custom Logic, Transforms, & Validation](#custom-logic-transforms--validation)
- [Bundled Types (`Schema.Types`)](#bundled-types-schematypes)
- [Interface Generation & Text Utilities](#interface-generation--text-utilities)
- [Design-Time Documentation (`<remarks>`)](#design-time-documentation-remarks)

## Overview

Library for serializing C# types to/from binary. Provides a Roslyn source generator that automatically implements `Read`/`Write` logic and rich `<remarks>` layout documentation.

**Warning: The design of this library is still in flux, so anticipate making changes when upgrading to future versions.**

## Credits

- [@connorhaigh](https://github.com/connorhaigh), whose [SubstreamSharp](https://github.com/connorhaigh/SubstreamSharp) library inspired substream reading.
- [@jefffhaynes](https://github.com/jefffhaynes), whose [BinarySerializer](https://github.com/jefffhaynes/BinarySerializer) attribute library inspired the schema attributes for configuring how binary data is read.
- [@Kermalis](https://github.com/Kermalis), whose [EndianBinaryIO](https://github.com/Kermalis/EndianBinaryIO) library inspired [Span](https://learn.microsoft.com/en-us/archive/msdn-magazine/2018/january/csharp-all-about-span-exploring-a-new-net-mainstay)-based performance improvements.
- [@Sergio0694](https://github.com/Sergio0694), whose [BinaryPack](https://github.com/Sergio0694/BinaryPack) generator inspired the schema source generator used to generate read/write methods.

## Usage

### Implementing binary schema classes

To write a binary schema class or struct, first have it implement `IBinarySerializable` or `IBinaryDeserializable` (or `IBinaryConvertible` for both).

Based on how complex your type is, you can implement `Read()`/`Write()` either automatically or manually.

#### Automatically

Annotate your `partial` class or struct with `[BinarySchema]`. The generator implements `Read(IBinaryReader br)` and/or `Write(IBinaryWriter bw)` automatically by processing fields and properties in declaration order.

Nested schema types are automatically serialized in place.

Some types need attributes to clarify binary wire representations. For example, booleans need `[IntegerFormat(IntegerType.Byte)]` (or `[IntegerFormat<byte>]` on .NET 7+ / `[IntegerFormat(typeof(byte))]`) to specify how many bytes represent the flag on disk.

Read-only primitive or `string` `const`/get-only members are validated on `Read` and emitted on `Write`, which is useful for fixed magic tags or padding.

#### Manually

For formats requiring custom logic (decompression, checksums, custom branching), annotate helper methods with `[RLogic]` / `[WLogic]` inside a `[BinarySchema]` type, or implement `Read(IBinaryReader br)` and/or `Write(IBinaryWriter bw)` directly.

`SchemaBinaryReader` and `SchemaBinaryWriter` provide rich binary primitives:

- **Integers & variable-length ints:** `byte`/`sbyte`/`short`/`ushort`/`int`/`uint`/`long`/`ulong`, `Int24`/`UInt24`, `Int128`/`UInt128`, `ULeb128`, `SLeb128`, `Vlq`, `ZigZag32`, and `ZigZag64`, plus dynamic `ReadInt64(IntegerType)` / `ReadUInt64(IntegerType)` / `WriteInt64` / `WriteUInt64`
- **Floating-point, decimal, & normalized integers:** `float`/`double`/`decimal`, two-byte half floats (`ReadHalf`/`WriteHalf` operating on `float`, and `ReadSystemHalf`/`WriteSystemHalf` operating on `System.Half`), fixed-point numbers, and normalized integers (`ReadUNorm8`/`ReadSNorm8`/`ReadUNorm16`/`ReadSNorm16`, plus `Write*`, `Assert*`, and bulk `*s`)
- **Strings, padding, & matrices:** `ReadString`/`WriteString`/`WriteStringWithExactCharCount`, `ReadNullTerminatedString`/`WriteNullTerminatedString`, `WriteRepeated(byte value, uint count)`, `ReadMatrix3x2`/`ReadMatrix4x4`, and `ReadMatrix3x2Transposed`/`WriteMatrix3x2Transposed`
- **Non-advancing & safe reads:** `Peek*`, `TryPeek*`, `TryRead*`, and `TryReadNew<T>`
- **Streaming, transforms, & delayed fixups:** `ScopedRead(Stream, ...)` / `ScopedRead(BinaryTransformHandler, ...)` / `ScopedRead(len, ...)` / `EnterScopedRead(len)`, symmetric `ScopedWrite(BinaryTransformHandler, ...)` / `ScopedWrite(Stream, ...)`, `WriteComputedFixup` / `WriteComputedFixupRelativeToScope`, and async `CompleteAndCopyToAsync(..., CancellationToken)`

### How to use a binary schema class

- **Stream / buffer readers & writers:** Instantiate `SchemaBinaryReader` (over a `Stream`, `byte[]`, or `ReadOnlyMemory<byte>`) or `SchemaBinaryWriter` and pass it into `Read(br)` / `Write(bw)` (or `MyType.ReadNew(br)`). Pass `SchemaValidationOptions.Strict` (`ValidatePadding = true`) to `SchemaBinaryReader` to assert that skipped alignment and padding bytes are zero (or match `FillByte`). For types using forward pointers (`[WPointerTo*]`), sizes (`[WSizeOf*]`), checksums (`[WChecksum]`), or deferred blocks (`[WDeferTo]`), call `bw.CompleteAndCopyTo(...)` (or `CompleteAndCopyToAsync`) when finished writing.
- **Span fast paths (.NET 8+):** On .NET 8+, use `SchemaSerializer` (`Deserialize<T>`, `DeserializeInto<T>`, `TryDeserializeFast<T>`, `Serialize<T>`, `TrySerializeFast<T>`, `ToArray<T>`) over `ReadOnlySpan<byte>`, `Span<byte>`, `ReadOnlyMemory<byte>`, or `IBufferWriter<byte>`. Eligible fixed-layout schema types automatically use generated zero-allocation Span paths and fall back to reader/writer streams transparently when needed.
- **Round-trip testing:** `BinarySchemaAssert` (`schema.binary.testing`) provides `WritesAndReadsIdentically`, `ReadsAndWritesIdentically`, and `WritesAllAndReadsIdentically` for unit-testing schema round-trips.

### Immutable records, `{ get; init; }`, & `ReadNew`

- Every non-abstract deserializable `[BinarySchema]` type generates a static `ReadNew(IBinaryReader br)` factory across all target frameworks (including `netstandard2.0`). On .NET 7+, types can implement `IBinaryDeserializable<TSelf>` and `IBinaryConvertible<TSelf>` (with `static abstract TSelf ReadNew(IBinaryReader br);`).
- Positional `record` / `readonly record struct` types (`[property: ...]` attributes on constructor parameters), `{ get; init; }` properties, and manual parameterized constructors deserialize fields into locals before invoking the constructor and object initializer.

## Quick-Reference Attribute Table

All wire-type attributes accepting `IntegerType` or `NumberType` also accept `typeof(T)` (e.g. `[IntegerFormat(typeof(ushort))]`) and, on .NET 7+, generic attribute subclasses (`[IntegerFormat<ushort>]`).

| Category | Attributes | Purpose |
| --- | --- | --- |
| **Core** | `[BinarySchema]`, `[BitFieldSchema]`, `[GenerateStructOfArrays]`, `[TrackMemberScopes]`, `[Ignore]` | Enable container/bitfield/SoA helper codegen; opt into cross-assembly dot-path scope tracking; exclude runtime members |
| **Numbers & Matrices** | `[IntegerFormat]`, `[NumberFormat]`, `[FixedPoint]`, `[ColumnMajor]` | Specify integer (including dynamic runtime width via `nameof(member)`), float/normalized/scaled wire formats, and column-major matrices |
| **Strings** | `[CharCount]`, `[RCharCount]`, `[WCharCountOf]`, `[StringByteCount]`, `[RStringByteCount]`, `[WStringByteCountOf]`, `[NullTerminated]`, `[TerminatedBy]`, `[StringEncoding]` | Control string character/byte counts, padding (`PadChar`/`TrimPadding`), terminators, and encodings |
| **Elements & Sequences** | `[ElementCount]`, `[RElementCount]`, `[WElementCountOf]`, `[SequenceByteCount]`, `[RSequenceByteCount]`, `[WSequenceByteCountOf]`, `[RUntilEof]`, `[UntilSentinel]`, `[UntilPredicate]`, `[StructOfArrays]`, `[PointersToElements*]`, `[RPointersToElements*]`, `[Inner*]` | Control sequence counts (including dynamic width & parallel arrays), EOF/sentinel termination, Struct-of-Arrays layouts, pointer tables, and nested dimensions |
| **Alignment, Padding, & Frames** | `[AlignStart]`, `[AlignEnd]`, `[ElementAlignStart]`, `[ElementAlignEnd]`, `[PadStart]`, `[PadEnd]`, `[SkipToPosition]`, `[FixedSize]` | Align stream positions, insert/skip padding bytes, seek monotonically forward, or enforce fixed container sizes |
| **Endianness** | `[Endianness]`, `[BomEndianness]`, `[BigEndian]`, `[LittleEndian]` | Override container or member byte order (static, member-bound, or BOM) on the reader/writer stack |
| **Expectations** | `[Magic]`, `[AssertBytes]` | Validate and emit fixed magic text or byte patterns with zero fields |
| **Conditionals** | `[If]`, `[RIf]`, `[RIfNot]`, `[RIfFlag]`, `[RIfNotEof]`, `[WHasValue]` | Read/write nullable members conditionally (immediate flag, member, comparison, bitmask, or `!Eof`) |
| **Unions & Chunk Loops** | `[SwitchOn]`, `[SwitchCase]`, `[SwitchCaseRange]`, `[SwitchDefault]`, `[SwitchTag]`, `[SwitchOnElements]`, `[Chunks]`, `[ChunkCase]`, `[ChunkDefault]` | Dispatch polymorphic/scalar/string/`KnownStruct` payloads (including computed `[Ignore]` tags and peeked tags) or IFF/RIFF/PNG-style tagged chunk loops |
| **Bit Fields** | `[BitFieldSchema]`, `[Bits]`, `[PadBits]` | Pack/unpack `partial struct` integer/float/`Half`/`UNorm`/`SNorm`/`[FixedPoint]` bitfields (`LsbFirst`/`MsbFirst`) |
| **Pointers, Scopes, & Deferred Blocks** | `[WPointerTo]`, `[WPointerToOrNull]`, `[RAtPointer]`, `[RAtPointerOrNull]`, `[BasePositionScope]`, `[WSizeOfBasePositionScope]`, `[WDeferTo]`, `[WEmitDeferredAtEnd]`, `[WEmitDeferredAt]`, `[ScopedSize]`, `[RScopedSize]`, `[RScopedToNextOffset]`, `[WSizeOfMember]`, `[WSizeOfStream]`, `[WChecksum]`, `[RPosition]`, `[SharedReference]` | Manage offsets (`Base`, `FromEnd`, `OffsetBias`, `PointerOrigin`, `AddressMask`, `Resolver`), deferred sections, base position scopes, bounded sub-reads, delayed sizes/checksums, and shared objects |
| **Parent, Context, & Index** | `IChildOf<T>`, `[ProvideToContext]`, `[InjectFromContext]`, `IIndexed` | Wire parent references, pass objects across arbitrary nesting depths, and assign element indices |
| **Hooks, Transforms, & Validation** | `[RLogic]`, `[WLogic]`, `[Transform]`, `[BinaryConverter]`, `[ValidateRange]`, `[Assert]` | Execute custom methods, `IBinaryTransform` stream transforms, `IBinaryConverter<T>` serializers, and range/predicate assertions |

## Supported Attributes

Attributes are used when automatically generating code. Read-only attributes are prefixed with `R`, and write-only attributes with `W`.

### Numbers, Matrices, & Enums

#### IntegerFormat

Specifies the integer wire representation (`IntegerType`, `typeof(T)`, `[IntegerFormat<T>]`, or a dynamic runtime member via `[IntegerFormat(nameof(TagSizeType))]`, including fixed sizes as well as `ULeb128`, `SLeb128`, `Vlq`, `ZigZag32`, and `ZigZag64`) for `bool`, `enum`, or integer conversions.

#### NumberFormat

Specifies a generalized binary number format (`NumberType`, `typeof(T)`, `[NumberFormat<T>]`, or dynamic `[NumberFormat(nameof(ComponentType))]`, including fixed integers, floating-point types, `UNorm8`/`SNorm8`/`UNorm16`/`SNorm16`, `Half`, `Int24`/`UInt24`, and varints) on numeric members, sequences, and `Matrix*`/`Vector*` fields.

#### FixedPoint

Reads/writes signed or unsigned fixed-point numbers (`(signBits, integerBits, fractionBits)`) into `float`, `double`, or `float[]`/`List<float>` sequence members (with 64-bit backing integers supported).

#### ColumnMajor

Marks a `Matrix4x4` or `Matrix3x2` member so rows and columns are stored column-major (transposed automatically on `Read` and `Write`).

### Strings

#### CharCount / RCharCount / WCharCountOf / StringByteCount / RStringByteCount / WStringByteCountOf

Designates a string member's length by either character count (`*CharCount*`) or encoded byte length (`*StringByteCount*`):

1. **Constant length** (`[CharCount(8)]` / `[StringByteCount(16)]`): reads/writes an exact character count or fixed byte buffer.
2. **Preceding count integer** (`[CharCount<byte>]` / `[StringByteCount<ushort>]`, or `IntegerType`/`typeof(T)`): reads/writes the length integer immediately before the string.
3. **Another member** (`[RCharCount(nameof(TextLength))]` + `[WCharCountOf(nameof(Text))]`, or `[RStringByteCount(nameof(ByteLen))]` + `[WStringByteCountOf(nameof(Text))]`): links a separate length member (or parallel array of lengths for a `string[]`/`List<string>` sequence).

`[CharCount]`, `[RCharCount]`, `[StringByteCount]`, and `[RStringByteCount]` also accept `PadChar` (default `'\0'`) and `TrimPadding` (default `true`).

```cs
[WCharCountOf(nameof(DynamicText))]
public byte TextLength { get; private set; }

[RCharCount(nameof(TextLength))]
public string DynamicText { get; set; } = "";

[CharCount(8, PadChar = ' ', TrimPadding = true)]
public string FixedText { get; set; } = "";

[StringByteCount<ushort>]
[StringEncoding(TextEncoding.Utf8)]
public string BytePrefixedText { get; set; } = "";
```

#### NullTerminated / TerminatedBy

- `[NullTerminated]`: reads until `'\0'` (`br.ReadNullTerminatedString(...)`) and appends `'\0'` on `Write` (`bw.WriteNullTerminatedString(...)`).
- `[TerminatedBy(';')]`: reads until a custom terminator character (`br.ReadUpTo(...)`) and writes the string followed by that terminator.

```cs
[NullTerminated]
public string Text { get; set; } = "";

[TerminatedBy(';')]
public string SemiColonDelimited { get; set; } = "";
```

#### StringEncoding

Configures the encoding (`TextEncoding`: `Ascii`, `Utf8`, `Utf16`, `Utf32`, `ShiftJis`, `Latin1`, `Windows1252`) for a `string` member or inline `string` sequence (`string[]`, `List<string>`, `ImmutableArray<string>`, etc.).

```cs
[StringEncoding(TextEncoding.ShiftJis)]
[NullTerminated]
public string JapaneseTitle { get; set; } = "";
```

### Elements & Sequences

*Note: Arrays (`T[]`, `T[,]`, `T[][]`), `Memory<T>`, `ReadOnlyMemory<T>`, `List<T>`, `ImmutableArray<T>`, inline `string` sequences, and custom collections implementing `ISchemaSequence<TSelf, T>`, `IConstLengthSchemaSequence<TSelf, T>`, or `IReadOnlySchemaSequence<TSelf, T>` are all supported.*

#### ElementCount / RElementCount / WElementCountOf / SequenceByteCount / RSequenceByteCount / WSequenceByteCountOf

Controls how a sequence's element count or total byte count is read and written:

1. **Constant count** (`[ElementCount(4)]` / `[SequenceByteCount(16)]`): fixed element count or byte count (unless the sequence is already fixed-length/readonly).
2. **Preceding count integer** (`[ElementCount<uint>]` / `[SequenceByteCount<uint>]`, or `[ElementCount(nameof(WidthType))]` where `WidthType` is an `IntegerType` member): reads/writes the count immediately before the sequence.
3. **Another member** (`[RElementCount(nameof(ItemCount))]` + `[WElementCountOf(nameof(Items))]`, or `[RSequenceByteCount(nameof(ByteCount))]` + `[WSequenceByteCountOf(nameof(Items))]`): links a separate length member for `Read` and `Write`.

```cs
[WElementCountOf(nameof(Items))]
public uint ItemCount { get; private set; }

[RElementCount(nameof(ItemCount))]
public ushort[] Items { get; set; } = [];

[ElementCount(4)]
public byte[] FourBytes { get; set; } = [];

[ElementCount<ushort>]
public List<float> PrefixedFloats { get; } = [];

[SequenceByteCount<byte>]
public ushort[] ByteSizedShorts { get; set; } = [];
```

#### RUntilEof / UntilSentinel / UntilPredicate

- `[RUntilEof]`: reads elements continuously until the current reader or scoped window (`[RScopedSize]`, `[RScopedToNextOffset]`, `[FixedSize]`) reaches EOF (`br.Eof`). Works on arrays and `List<T>` (including dynamic `[NumberFormat]` / `[IntegerFormat]` element widths).
- `[UntilSentinel(sentinel, IncludeTerminator = false)]`: reads elements until `sentinel` is encountered. On `Write`, appends `sentinel` automatically unless `IncludeTerminator = true` (in which case the sequence must already end with `sentinel`).
- `[UntilPredicate(nameof(IsEnd), IncludeTerminator = false, Terminator = nameof(CreateEnd))]`: reads until the predicate returns true; on `IBinaryConvertible` with `IncludeTerminator = false`, invokes `Terminator` to write the trailing entry.

```cs
[RUntilEof]
public byte[] TrailingBytes { get; set; } = [];

[UntilSentinel(0xFFFF)]
public ushort[] TerminatedIndices { get; set; } = [];
```

#### StructOfArrays / GenerateStructOfArrays

- `[StructOfArrays]` marks a sequence member (`T[]`, `List<T>`, etc.) to serialize and deserialize in Struct-of-Arrays (SoA) layout—reading/writing all values of element member A, then all values of element member B, and so on—while exposing normal AoS element objects in C#.
- When the element type is defined in another assembly, annotate the element container with `[GenerateStructOfArrays]` so its SoA helpers are emitted publicly.

```cs
[BinarySchema]
[GenerateStructOfArrays]
public partial struct VertexSoa : IBinaryConvertible {
  public float X { get; set; }
  public float Y { get; set; }
  public float Z { get; set; }
}

[BinarySchema]
public partial class SoaMesh : IBinaryConvertible {
  [WElementCountOf(nameof(Vertices))]
  public ushort VertexCount { get; private set; }

  // Reads/writes: X[VertexCount], then Y[VertexCount], then Z[VertexCount]
  [StructOfArrays]
  [RElementCount(nameof(VertexCount))]
  public VertexSoa[] Vertices { get; set; } = [];
}
```

#### PointersToElements / PointersToElementsOrNull / RPointersToElements / RPointersToElementsOrNull

Serializes a contiguous pointer table directly over `T[]` or `List<T>` elements (containers including `IChildOf<T>`/`IIndexed`, primitives, known structs, or strings):

- **On `Read`:** reads `N` pointers and deserializes each element at its target offset (`br.ScopedReadAt(ptr, ...)`). With `*OrNull` (default `nullValue = 0`), matching pointers yield `null`.
- **On `Write`:** `[PointersToElements*]` writes `N` delayed pointer placeholders followed by element payloads either inline or inside a `[WDeferTo]` queue (`[RPointersToElements*]` skips writing the pointer table).
- **Relative bases, scaling, & resolvers:** supports optional `Base`, `BaseQueue` (writable variants), `SelfRelative`, `BytesPerUnit`, `OffsetBias`, `PointerOrigin`, `FromEnd` / `AddressMask` / `Resolver` (`[RPointersToElements*]`), and generic `<T>` variants (`[PointersToElementsOrNull<ushort>(0xFFFF)]`).

```cs
[BinarySchema]
[WEmitDeferredAtEnd("Strings")]
public partial class StringTable : IBinaryConvertible {
  [ElementCount<uint>]
  [PointersToElementsOrNull<uint>]
  [NullTerminated]
  [WDeferTo("Strings")]
  public string?[] Names { get; set; } = [];
}
```

#### Parallel Sequence Counts, Pointers, & Inner (`[Inner*]`) Attributes

- `[RAtPointer*]`, `[WPointerTo*]`, `[RElementCount]`, `[WElementCountOf]`, `[RCharCount]`, `[WCharCountOf]`, `[RStringByteCount]`, `[WStringByteCountOf]`, `[RSequenceByteCount]`, and `[WSequenceByteCountOf]` can bind directly to parallel offset/count arrays or lists (indexed automatically per element) when targeting sequences.
- Use `[Inner*]` attributes to configure inner dimensions of jagged sequences (`T[][]`, `List<List<T>>`) or per-string counts inside string sequences (`[InnerElementCount]`, `[InnerRElementCount]`, `[InnerRSequenceByteCount]`, `[InnerUntilSentinel]`, `[InnerRUntilEof]`, `[InnerCharCount]`, `[InnerNullTerminated]`, `[InnerTerminatedBy]`):

```cs
[BinarySchema]
public sealed partial class JaggedTracks : IBinaryConvertible {
  [UntilSentinel((byte) 0xFF)]
  [WElementCountOf(nameof(Tracks))]
  private List<byte> trackCounts_ = [];

  [InnerRElementCount(nameof(trackCounts_))]
  public uint[][] Tracks { get; set; } = [];
}
```

### Alignment, Padding, & Fixed Frames

#### AlignStart / AlignEnd / ElementAlignStart / ElementAlignEnd

`[AlignStart]` aligns a member's offset (relative to the stream start or enclosing `[BasePositionScope]`) before reading/writing, and `[AlignEnd]` aligns after a member or at the end of a container type. `[ElementAlignStart]` and `[ElementAlignEnd]` apply the same pre-/post-alignment around each element of a sequence (including outside each element's `SizeType` scope on `[SwitchOnElements]`, guarding `!br.Eof` on read). All accept either a constant alignment or another integer member (`nameof(...)`), plus an optional `FillByte` on write.

```cs
[BinarySchema]
[AlignEnd(16)]
public partial class AlignedStruct : IBinaryConvertible {
  [AlignEnd(4)]
  public byte Tag { get; set; }

  // Forces starting offset to a multiple of 4 (0, 4, 8, 12, ...)
  [AlignStart(4)]
  public int AlignedProperty { get; set; }

  public uint DynamicAlign { get; set; }

  // Aligns using another member's value
  [AlignStart(nameof(DynamicAlign))]
  public ushort DynamicallyAligned { get; set; }
}
```

#### PadStart / PadEnd

Skips a fixed number of bytes before (`[PadStart]`) or after (`[PadEnd]`) a member—or at the end of a container with `[PadEnd]` (`br.Position += count;` on read; `bw.WriteZeros(count)` or `bw.WriteRepeated(fillByte, count)` when `FillByte != 0` on write)—without declaring a dummy field. Padded byte counts are included in `SCHEMA_SIZE` and offset remarks.

```cs
[BinarySchema]
[PadEnd(4)]
public partial class PaddedHeader : IBinaryConvertible {
  public ushort Magic { get; set; }

  [PadStart(6, FillByte = 0xAA)]
  [PadEnd(2)]
  public uint PayloadOffset { get; set; }
}
```

#### SkipToPosition / FixedSize

- `[SkipToPosition(bytePosition, FillByte = 0)]` advances monotonically forward to a container-relative byte offset right before reading or writing the annotated member (zero-padding or writing `FillByte` across the gap on write), without restoring the cursor afterward.
- `[FixedSize(sizeBytes, FillByte = 0)]` enforces an exact serialized byte size for a container—seeking to `frameStart + sizeBytes` on read and padding trailing bytes with `FillByte` on write—while setting `SCHEMA_SIZE` and enabling Span fast-path eligibility.

```cs
[BinarySchema]
[FixedSize(0x20)]
public sealed partial class FixedEntry : IBinaryConvertible {
  [SkipToPosition(0x04)]
  public uint Flags { get; set; }

  [SkipToPosition(0x10)]
  public int TargetId { get; set; }
}
```

### Endianness

#### Endianness / BigEndian / LittleEndian

Forces a container or member to use a specific [endianness](https://en.wikipedia.org/wiki/Endianness). Use either `[Endianness(Endianness.BigEndian)]` / `[Endianness(Endianness.LittleEndian)]` or the shorthand `[BigEndian]` / `[LittleEndian]` attributes. Conflicting endianness attributes on the same symbol are rejected at compile time. Tracked via a stack inside `IBinaryReader` / `IBinaryWriter`; when unspecified, inherits the enclosing endianness.

```cs
[BinarySchema]
[BigEndian]
public partial class BigEndianType : IBinaryConvertible {
  public uint BigEndianValue { get; set; }

  [LittleEndian]
  public int LittleEndianProperty { get; set; }
}
```

#### BomEndianness

Reads/writes a 16-bit byte-order mark (BOM) on a `ushort` or `Endianness` member (`[BomEndianness(bigEndianBom = 0xFEFF)]`) and pushes that byte order onto the reader/writer stack for subsequent members in scope.

```cs
[BinarySchema]
public partial class BomFile : IBinaryConvertible {
  [BomEndianness]
  public Endianness ByteOrder { get; set; }

  public uint PayloadValue { get; set; }
}
```

### Expectations & Ignore

#### Magic / AssertBytes / Const Members

- `[Magic("TEXT")]` (with optional `TextEncoding` and `NullTerminated = true`) and `[AssertBytes(0x01, 0x02, ...)]` on a container type or member validate expected bytes on `Read` and emit them on `Write` with zero instance fields.
- `const` primitive or `string` fields on `[BinarySchema]` containers are likewise asserted on `Read`, emitted on `Write`, and folded into `SCHEMA_SIZE`.

```cs
[BinarySchema]
[Magic("CHNK")]
public partial class ChunkEnvelope : IBinaryConvertible {
  private const ushort FormatVersion = 1;
  public uint Payload { get; set; }
}
```

#### Ignore

Excludes a field or property from binary serialization.

*Note: `IChildOf<TParent>.Parent` and `IIndexed.Index` are automatically ignored.*

```cs
[Ignore]
public int ignoredField;

[Ignore]
public int IgnoredProperty { get; set; }

[CharCount(4)]
public string Magic { get; set; } = "";

[Ignore]
public MagicType Type => this.Magic switch {
  "IMGE" => MagicType.Image,
  "SOND" => MagicType.Sound,
  "TEXT" => MagicType.Text,
  _      => MagicType.Unknown,
};
```

### Conditionals

#### If / RIf / RIfNot / RIfFlag / RIfNotEof / WHasValue

Marks that a nullable field or property is conditional:

1. **Immediate boolean flag** (`[If(IntegerType.Byte)]`, `[If(typeof(byte))]`, or `[If<byte>]`): reads/writes a boolean integer immediately before the member (`this.Value != null` on write).
2. **Boolean or negated member** (`[RIf(nameof(HasValue))]`, `[RIfNot(nameof(OmitTag))]`): reads the member when true/false (clears to `null` otherwise).
3. **Bitmask/enum flag check** (`[RIfFlag(nameof(ModeFlags), MyFlags.HasExtra)]`): reads the member when `(ModeFlags & MyFlags.HasExtra) != 0`.
4. **Comparison against a member** (`[RIf(nameof(Version), IfCompare.GreaterOrEqual, 2)]`): supports `Equal`, `NotEqual`, `Less`, `LessOrEqual`, `Greater`, and `GreaterOrEqual` on numbers, chars, bools, and enums.
5. **End-of-stream check** (`[RIfNotEof]`): reads the member only when `!br.Eof` (`null` at EOF).
6. **Write presence flag** (`[WHasValue(nameof(ConditionalMember))]`): pairs with `[RIf]` to automatically write `1`/`true` when `ConditionalMember != null` and `0`/`false` when `null`.

*Note on `Write`:* On write, `[RIf]` / `[RIfNot]` / `[RIfFlag]` guard serialization with a `this.Member != null` check (writing the member payload only when non-null). Pair `[RIf]` with `[WHasValue]` if the flag member itself should also be automatically populated during `Write`.

```cs
[BinarySchema]
public partial class ConditionalPacket : IBinaryConvertible {
  [WHasValue(nameof(HasValueConditional))]
  [IntegerFormat<byte>]
  public bool HasValue { get; private set; }

  [IntegerFormat<byte>]
  public bool OmitTag { get; private set; }

  public uint ModeFlags { get; private set; }
  public ushort Version { get; private set; }

  [RIf(nameof(HasValue))]
  public int? HasValueConditional { get; set; }

  [RIfNot(nameof(OmitTag))]
  public short? OptionalTag { get; set; }

  [RIfFlag(nameof(ModeFlags), 0x4u)]
  public byte? ExtraFlagByte { get; set; }

  [RIf(nameof(Version), IfCompare.GreaterOrEqual, 2)]
  public uint? SinceV2 { get; set; }

  [If<uint>]
  public ushort? ConditionalWithImmediateFlag { get; set; }
}
```

### Discriminated Unions & Chunk Loops

#### SwitchOn / SwitchCase / SwitchCaseRange / SwitchDefault / SwitchTag / SwitchOnElements

Reads and writes polymorphic interfaces/base classes or scalar/string/`KnownStruct` union targets:

- **External tag (`[SwitchOn]`):** switches on an earlier member or computed `[Ignore]` property (for masked opcodes or tag classes).
- **Inline sequence tags (`[SwitchOnElements]`):** reads/writes tag-prefixed element streams (`List<T>` / `T[]`). Supports optional `SizeType` (and `IncludedHeaderBytes`), `EndTag` (with `EndTagIncludesSize`), `TagCharCount` for string tags, and `PeekTag = true` (peeks the tag to dispatch/`EndTag`-check and rewinds so the case type reads from byte 0 without duplicating the tag byte on write).
- **Case mapping & tag injection:** `[SwitchCase(tag, typeof(T))]` also supports multi-tag `[SwitchCase(typeof(T), tag1, tag2, ...)]`, inclusive integral/enum ranges via `[SwitchCaseRange(startTag, endTag, typeof(T))]`, and `[SwitchDefault(typeof(T))]`. Annotate a case property, field, or constructor parameter with `[SwitchTag]` to receive the dispatched tag value automatically.

```cs
[BinarySchema]
public sealed partial class OpcodePacket : IBinaryDeserializable {
  public OpcodeKind Tag { get; set; }

  [SwitchOn(nameof(Tag))]
  [SwitchCase(typeof(NoopOpcode), OpcodeKind.NOOP, OpcodeKind.NOP_ALT)]
  [SwitchCaseRange(OpcodeKind.UNK_START, OpcodeKind.UNK_END, typeof(UnhandledOpcode))]
  public IOpcode Command { get; private set; }
}

[BinarySchema]
public sealed partial class UnhandledOpcode : IOpcode {
  [SwitchTag]
  public OpcodeKind Tag { get; set; }

  public uint Param { get; set; }
}

[BinarySchema]
public sealed partial class CommandStream : IBinaryConvertible {
  [SwitchOnElements(typeof(OpcodeKind), PeekTag = true, EndTag = OpcodeKind.END)]
  [SwitchCase(OpcodeKind.NOOP, typeof(GbiNoop))]
  [SwitchCaseRange(OpcodeKind.UNK_START, OpcodeKind.UNK_END, typeof(UnhandledGbi))]
  public List<IGbiCommand> Commands { get; } = [];
}
```

#### Chunks / ChunkCase / ChunkDefault

Reads and writes tagged IFF/RIFF/PNG chunk loops (`[Chunks]` + `[ChunkCase]` + `[ChunkDefault]`):

- **On `Read`:** loops reading tags and optional sized windows until EOF / `EndTag`, dispatching matching chunks and skipping unknown sized chunks (or capturing them via `[ChunkDefault]`).
- **On `Write`:** preserves the exact chunk ordering recorded in `Chunks`.
- **UI & mutation API (`IChunks` / `IChunks<TTag, TValueBase>`):** Writable `[Chunks]` containers require getter-only `partial` properties (`T?` singletons, `IReadOnlyList<T>` repeatable lists) and automatically implement `IChunks<TTag, TValueBase> : IChunks`, exposing `Chunks`, `AddChunk`, `AddChunks`, `RemoveChunkAt`, `MoveChunk`, `ClearChunks`, per-member `Set*` / `Add*` mutators, and `ChunkDescriptors`.

```cs
[BinarySchema]
[Chunks(typeof(string), SizeType = IntegerType.UInt32, TagCharCount = 4, EndTag = "IEND")]
public partial class ChunkedDocument : IBinaryConvertible {
  [ChunkCase("HEAD")]
  public partial HeaderChunk? Header { get; }

  [ChunkCase("DATA")]
  public partial IReadOnlyList<DataBlock> Blocks { get; }

  [ChunkDefault]
  public partial IReadOnlyList<byte[]> UnknownChunks { get; }
}
```

### Bit Fields

#### BitFieldSchema / Bits / PadBits

Generates zero-allocation bit-packed `partial struct` types backed by an unsigned `RawValue` (`IntegerType.Byte`, `UInt16`, `UInt24`, `UInt32`, `UInt64`, or generic/typeof equivalent such as `[BitFieldSchema<ushort>]` / `[BitFieldSchema(typeof(ushort))]`). Supports `BitOrder.LsbFirst` (default) or `BitOrder.MsbFirst`, `[BigEndian]` / `[LittleEndian]`, compile-time bit-budget checks (`AllowUnusedBits = true` to allow unused high bits), `[PadBits(n)]` gaps, sign extension for signed members, `bool` 1-bit flags, floats (`UNorm` / `SNorm` / `[FixedPoint]`), and enums. Each generated partial property receives `<remarks>` showing its bit range and hex mask.

*Note: Generated bitfield properties use C# 13 `partial` properties, so projects targeting .NET 8 or `netstandard2.0` must set `<LangVersion>13</LangVersion>` (or later); .NET 9+ enables C# 13 by default.*

```cs
[BitFieldSchema<ushort>]
[BigEndian]
public partial struct VertexFlags : IBinaryConvertible {
  [Bits(1)]
  public partial bool HasNormals { get; set; }

  [Bits(5)]
  public partial sbyte Bias { get; set; }

  [PadBits(2)]
  [Bits(8)]
  public partial byte MaterialIndex { get; set; }
}
```

### Pointers, Scopes, & Deferred Blocks

#### WPointerTo / WPointerToOrNull

Marks an integer member as a delayed write-time pointer holding the offset of another member (by default relative to stream start or enclosing `[BasePositionScope]`). `[WPointerToOrNull(nameof(Member), nullValue: 0)]` writes `nullValue` when `Member` is `null`.

Optional modes:
- `Base = nameof(Member)` (or a path like `nameof(Parent.DataStart)`): writes `targetPos - basePos`.
- `BaseQueue = "Data"`: writes `targetPos - queueStartPos`.
- `SelfRelative = true`: writes `targetPos - pointerFieldPos`.
- `OffsetBias = N` / `PointerOrigin = N`: adds a fixed bias or subtracts a RAM/segment origin (`targetPos + PointerOrigin` on write).
- `BytesPerUnit = N`: scales pointer units (must divide cleanly).

#### RAtPointer / RAtPointerOrNull

Temporarily seeks to a member pointer (`[RAtPointer(nameof(DataOffset))]`) or fixed constant offset (`[RAtPointer(0x20)]`) during `Read`, restoring `br.Position` afterward, without affecting `Write`. `[RAtPointerOrNull(nameof(DataOffset), nullValue: 0)]` assigns `null` when matched. Supports `Base`, `FromEnd = true`, `OffsetBias`, `PointerOrigin` (subtracts origin from the stored address), `AddressMask`, `SelfRelative = true`, `BytesPerUnit`, and `Resolver`.

```cs
[BinarySchema]
public partial class OffsetPacket : IBinaryConvertible {
  [WPointerToOrNull(nameof(Label), nullValue: 0)]
  public uint LabelOffset { get; private set; }

  [RAtPointer(0x10)]
  public uint FixedHeaderValue { get; set; }

  [RAtPointerOrNull(nameof(LabelOffset), nullValue: 0)]
  [NullTerminated]
  public string? Label { get; set; }
}
```

#### Custom Pointer Resolvers (`ISchemaPointerResolver<in TAddress>`)

Set `Resolver = nameof(...)` on `[RAtPointer]`, `[RAtPointerOrNull]`, `[RPointersToElements]`, or `[RPointersToElementsOrNull]` to resolve non-linear addresses (such as segmented N64 RAM addresses or external bank files) via an `ISchemaPointerResolver<TAddress>` instance (commonly supplied through `[InjectFromContext]`):

```cs
public sealed class BankResolver : ISchemaPointerResolver<uint> {
  public bool TryOpenReaderAt(uint address, out IBinaryReader? reader) {
    // Open a reader positioned in the target bank/segment (disposed automatically after read)
    ...
  }
}

[BinarySchema]
public sealed partial class SegmentedHeader : IBinaryDeserializable {
  [InjectFromContext]
  public BankResolver Resolver { get; set; } = null!;

  public uint VerticesSegmentedAddress { get; set; }

  [RAtPointer(nameof(VerticesSegmentedAddress), Resolver = nameof(Resolver))]
  [ElementCount(16)]
  public float[] Positions { get; set; } = [];
}
```

#### SharedReference

Deduplicates out-of-line class containers or strings by physical stream address on `Read` (reusing existing instances) and by reference identity on `Write` (emitting shared payloads once and aliasing `[WPointerTo*]` / `[PointersToElements*]` offsets).

#### WDeferTo / WEmitDeferredAtEnd / WEmitDeferredAt

Defers write-time serialization of out-of-line members into named queues, flushed either at the end of `Write` in `[WEmitDeferredAtEnd]` order (inside `[BasePositionScope]` and container endianness, before `[AlignEnd]`) or mid-container before a specific member/`[WLogic]` method via `[WEmitDeferredAt("queueName")]`.

- Child/element/`[SwitchCase]` containers can use `[WDeferTo]` to feed an ancestor's `[WEmitDeferredAtEnd]` / `[WEmitDeferredAt]` within the same `[BasePositionScope]`.

```cs
[BinarySchema]
[BasePositionScope]
[WEmitDeferredAtEnd("Data")]
[WEmitDeferredAtEnd("Strings")]
public partial class DeferredQueueArchive : IBinaryConvertible {
  [WPointerTo(nameof(Name))]
  public uint NameOffset { get; private set; }

  [WPointerTo(nameof(Payload))]
  public uint PayloadOffset { get; private set; }

  [RAtPointer(nameof(NameOffset))]
  [NullTerminated]
  [WDeferTo("Strings")]
  public string Name { get; set; } = "";

  [RAtPointer(nameof(PayloadOffset))]
  [WDeferTo("Data")]
  public byte[] Payload { get; set; } = [];
}
```

#### BasePositionScope / TrackMemberScopes

- `[BasePositionScope]` wraps a container's serialization in `PushBasePositionScope()` / `PopBasePositionScope()`, making `[WPointerTo*]`, `[RAtPointer*]`, and alignment relative to that container's start rather than the outer stream start.
- `[TrackMemberScopes]` opts a child container into write-time member scope tracking so containers in **other** assemblies can reference its nested members via dot-separated paths (such as `[WPointerTo("Child.Payload")]` or `[WSizeOfMember("Child.Payload")]`).

#### ScopedSize / RScopedSize / RScopedToNextOffset

Clamps `IBinaryReader` reads to a bounded sub-window (`br.ScopedRead(...)`, advancing past unread trailing bytes and bounding `[RUntilEof]`):

- `[ScopedSize<uint>(includedHeaderBytes: 0)]` (or `IntegerType` / `typeof(T)`): reads an immediate size prefix on `Read` and automatically measures/patches written bytes (`bw.ScopedWrite(...)`) on `Write`.
- `[ScopedSize(16)]`: clamps reads to `16` bytes on `Read`, and asserts/zero-pads up to `16` bytes on `Write`.
- `[RScopedSize(nameof(PayloadSize), includedHeaderBytes: 0)]`: uses another member's value on `Read` (commonly paired with `[WSizeOfMember]`). `BytesPerUnit` and `IncludedHeaderBytes` are supported on `[ScopedSize]`, `[RScopedSize]`, `[WSizeOfMember]`, and `[WSizeOfStream]`.
- `[RScopedToNextOffset(nameof(Offsets))]`: clamps each element read to the next offset for chunk/entry tables without explicit size fields. Supports `EndOffset`, `TotalSize`, `IncludedHeaderBytes`, `BytesPerUnit`, `SkipZero = true` (skips zero offsets as empty/null), and `SiblingOffsets` (bounds against the nearest subsequent non-zero offset across sibling offset tables).

```cs
[BinarySchema]
public partial class SizedPacket : IBinaryConvertible {
  [WSizeOfMember(nameof(ExplicitBody))]
  public uint ExplicitSize { get; private set; }

  [RScopedSize(nameof(ExplicitSize))]
  public Payload ExplicitBody { get; } = new();

  [ScopedSize<uint>]
  public Payload ImmediateBody { get; } = new();
}
```

#### RPosition

Reads (`long` setter) or asserts (`long` getter-only) `br.Position` without consuming stream bytes.

#### WSizeOfMember / WSizeOfBasePositionScope / WSizeOfStream / WChecksum

Populates an integer member automatically at write time using delayed fixups:

- `[WSizeOfMember(nameof(Member))]`: writes the serialized byte size of `Member` (with optional `BytesPerUnit` / `IncludedHeaderBytes`).
- `[WSizeOfBasePositionScope]`: writes the serialized byte size of the innermost enclosing `[BasePositionScope]` container (with optional `BytesPerUnit` / `IncludedHeaderBytes`).
- `[WSizeOfStream]`: writes the total serialized byte length of the enclosing stream.
- `[WChecksum(nameof(ComputeMethod), nameof(StartMember), EndMember = nameof(EndMember))]`: computes a checksum/hash over written bytes from `StartMember` through `EndMember` (or `StartMember`'s end when omitted) via `ReadOnlySpan<byte>` and patches the slot before flushing.

### Parent, Context, & Index

#### IChildOf&lt;TParent&gt;

Marks a type as a child of `TParent` (class, abstract base class, or interface) and automatically passes `this` to `Parent` before reading or writing (for direct members, elements, and union cases).

```cs
[BinarySchema]
public partial class ParentType : IBinaryConvertible {
  [IntegerFormat<byte>]
  public bool ChildHasSomeField { get; set; }

  public ChildType Child { get; } = new();
}

[BinarySchema]
public partial class ChildType : IBinaryConvertible, IChildOf<ParentType> {
  // Automatically skipped during serialization.
  public ParentType Parent { get; set; } = null!;

  [Ignore]
  private bool HasSomeField => this.Parent.ChildHasSomeField;

  [RIf(nameof(HasSomeField))]
  public int? SomeField { get; set; }
}
```

#### ProvideToContext / InjectFromContext

Zero-hop ancestor context injection across arbitrary nesting depths without chaining `Parent.Parent` properties (crosses `[BasePositionScope]` boundaries and preserves deferred `[WDeferTo]` writes):

- `[ProvideToContext]` (or `[ProvideToContext(typeof(IExported))]`): on a container type, exposes `this` for the duration of `Read`/`Write`; on a member (including `[Ignore]` computed properties), exposes that member's value to subsequent sibling members and their descendants.
- `[InjectFromContext]`: injects the nearest matching provided instance (or `null` when nullable `T?`, allowing optional or caller-provided values via `br.PushProvided(...)`). Checked at compile time against ancestor providers.

```cs
public interface IVersionHeader {
  byte Version { get; }
}

[BinarySchema]
[ProvideToContext(typeof(IVersionHeader))]
public partial class FileRoot : IBinaryConvertible, IVersionHeader {
  public byte Version { get; set; }
  public NestedGroup Group { get; } = new();
}

[BinarySchema]
public partial class LeafBlock : IBinaryConvertible {
  [InjectFromContext]
  private IVersionHeader header_ = null!;

  [Ignore]
  private bool HasExtra => this.header_.Version >= 2;

  [RIf(nameof(HasExtra))]
  public uint? Extra { get; set; }
}
```

#### IIndexed

When an element type implements `IIndexed`, Schema automatically assigns `e.Index = i` on each element during both `Read` and `Write`, and automatically excludes the `Index` property from binary serialization.

```cs
[BinarySchema]
public partial class IndexedEntry : IBinaryConvertible, IIndexed {
  public int Index { get; set; }
  public uint Value { get; set; }
}
```

### Custom Logic, Transforms, & Validation

#### RLogic / WLogic / Transform / BinaryConverter / ValidateRange / Assert

- `[RLogic]` / `[WLogic]`: execute custom inline helper methods (`void Method(IBinaryReader br)` / `void Method(IBinaryWriter bw)`).
- `[Transform(typeof(T))]` / `[Transform<T>]`: wrap a container or member (such as compression or XOR obfuscation) in an `IBinaryTransform` (`Decode`/`Encode`) backed by symmetric `br.ScopedRead` / `bw.ScopedWrite` sub-streams.
- `[BinaryConverter(typeof(T))]` / `[BinaryConverter<T>]`: delegate any arbitrary property/field type to an `IBinaryConverter<T>`.
- `[ValidateRange(min, max)]` & `[Assert(nameof(Predicate))]`: emit inline assertions after reading and before writing (on both members and containers).

## Bundled Types (`Schema.Types`)

`Schema.Types.dll` is bundled in the `schema` package and provides common ready-to-use binary schema structs and chunk helpers:

- **Chunks:** `FourCc`, `MagicChunk16<T>` / `MagicChunk32<T>` / `MagicChunk64<T>`, `SizedChunk16<T>` / `SizedChunk32<T>` / `SizedChunk64<T>`, `UnknownChunk`, `IMagicChunk<T>`, `ISizedChunk<T>`
- **Colors:** `Argb32`, `Bgra32`, `Rgb24`, `Rgb565`, `Rgba32`, `Rgba4444`, `Rgba5551`, `Rgba1010102`
- **Vectors & Matrices:** `Vector2d`/`3d`/`4d` (`double`), `Vector2i`/`3i`/`4i` (`int`), `Vector2s`/`3s`/`4s` (`short`), `Vector2us`/`3us`/`4us` (`ushort`), `Vector2b`/`3b`/`4b` (`sbyte`), and row-major `Matrix3x3`/`Matrix3x4`/`Matrix4x3`
- **Timestamps:** `DosDateTime`, `UnixTimestamp32`, `UnixTimestamp64`

## Interface Generation & Text Utilities

- **`[GenerateInterface]`:** Generates a read-only interface declaring all public members of the annotated `partial` class or struct (`[BinarySchema]` or plain types).
- **Structured Text IO:** For text formats, Schema provides manual runtime helpers via `SchemaTextReader` (`ITextReader`, supporting delimiter-based parsing, hex/float arrays, matches, and `TryRead*`), `IndentedStreamWriter` (`ITextWriter`), and the `ITextDeserializable` / `ITextSerializable` (`ITextConvertible`) interfaces.

## Design-Time Documentation (`<remarks>`)

For every `[BinarySchema]` and `[BitFieldSchema]` type, Schema generates XML `<remarks>` documentation alongside partial `SCHEMA_SIZE` constants (for fixed-size types) so IDE tooltips show exact or minimum byte sizes, endianness/scope metadata, sequential member hex offsets, `[SkipToPosition]`/`[FixedSize]`/`[Pad]`/`Align` advances, `[StructOfArrays]` plane layouts, out-of-line `[RAtPointer*]`/`[WDeferTo]` targets, and bit ranges with hex masks for `[BitFieldSchema]` properties.
