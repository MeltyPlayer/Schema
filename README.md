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
  - [Alignment & Padding](#alignment--padding)
  - [Endianness](#endianness)
  - [Conditionals](#conditionals)
  - [Discriminated Unions & Chunk Loops](#discriminated-unions--chunk-loops)
  - [Custom Method Hooks, Transforms, Converters, & Validation](#custom-method-hooks-transforms-converters--validation)
  - [Parent, Context, & Index](#parent-context--index)
  - [Ignore](#ignore)
  - [Zero-Overhead Expectations & Constants](#zero-overhead-expectations--constants)
  - [Bit Fields](#bit-fields)
  - [Numbers, Matrices, & Enums](#numbers-matrices--enums)
  - [Strings](#strings)
  - [Elements & Sequences](#elements--sequences)
  - [Pointers, Memory Layout, Scoped Reads, & Deferred Blocks](#pointers-memory-layout-scoped-reads--deferred-blocks)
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

Instantiate `SchemaBinaryReader` or `SchemaBinaryWriter` over a `Stream` (or buffer) and pass it into `Read(br)` / `Write(bw)` (or `MyType.ReadNew(br)`) on your root schema object. For types using forward pointers (`[WPointerTo*]`), checksums (`[WChecksum]`), or deferred queues (`[WDeferTo]`), call `bw.CompleteAndCopyTo(outStream)` (or `CompleteAndCopyToAsync`) when finished writing.

### Immutable records, `{ get; init; }`, & `ReadNew`

- Every non-abstract deserializable `[BinarySchema]` type generates a static `ReadNew(IBinaryReader br)` factory across all target frameworks (including `netstandard2.0`). On .NET 7+, types can implement `IBinaryDeserializable<TSelf>` and `IBinaryConvertible<TSelf>` (with `static abstract TSelf ReadNew(IBinaryReader br);`).
- Positional `record` / `readonly record struct` types (`[property: ...]` attributes on constructor parameters), `{ get; init; }` properties, and manual parameterized constructors deserialize fields into locals before invoking the constructor and object initializer. Member-level `[ProvideToContext]` / `[InjectFromContext]`, `[Transform]`, and container `[Assert]` are supported; container self-`[ProvideToContext]` and `IChildOf<Parent>` cycles on constructor-initialized containers are diagnosed at compile time.

## Quick-Reference Attribute Table

All wire-type attributes accepting `IntegerType` or `NumberType` also accept `typeof(T)` (e.g. `[IntegerFormat(typeof(ushort))]`) and, on .NET 7+, generic attribute subclasses (`[IntegerFormat<ushort>]`).

| Category | Attributes | Purpose |
| --- | --- | --- |
| **Core & Performance** | `[BinarySchema]`, `[BitFieldSchema]`, `[Ignore]` | Enable container/bitfield codegen; skip runtime members |
| **Alignment & Padding** | `[AlignStart]`, `[AlignEnd]`, `[ElementAlignStart]`, `[ElementAlignEnd]`, `[PadStart]`, `[PadEnd]` | Align stream positions (per member/container or per sequence element) or insert/skip fixed padding bytes (optional `FillByte`) |
| **Endianness** | `[Endianness]`, `[BomEndianness]`, `[BigEndian]`, `[LittleEndian]` | Override container or member byte order (static, member-bound, or BOM) on the reader/writer stack |
| **Conditionals** | `[If]`, `[RIf]`, `[RIfNot]`, `[RIfFlag]`, `[RIfNotEof]`, `[WHasValue]` | Read/write nullable members conditionally (immediate flag, member, comparison, bitmask, or `!Eof`) |
| **Unions & Chunk Loops** | `[SwitchOn]`, `[SwitchCase]`, `[SwitchDefault]`, `[SwitchOnElements]`, `[Chunks]`, `[ChunkCase]`, `[ChunkDefault]` | Dispatch polymorphic/scalar/string/`KnownStruct` payloads or IFF/RIFF/PNG-style tagged chunk loops |
| **Hooks, Transforms, & Validation** | `[RLogic]`, `[WLogic]`, `[Transform]`, `[BinaryConverter]`, `[ValidateRange]`, `[Assert]` | Execute custom methods, `IBinaryTransform` stream transforms, `IBinaryConverter<T>` serializers, and range/predicate assertions |
| **Context & Parent** | `[ProvideToContext]`, `[InjectFromContext]` | Pass objects down arbitrary container nesting depths across scopes |
| **Expectations** | `[Magic]`, `[AssertBytes]` | Validate and emit fixed magic text or byte patterns with zero fields |
| **Bit Fields** | `[BitFieldSchema]`, `[Bits]`, `[PadBits]` | Pack/unpack `partial struct` integer/float/`Half`/`UNorm`/`SNorm`/`[FixedPoint]` bitfields (`LsbFirst`/`MsbFirst`) |
| **Numbers & Matrices** | `[IntegerFormat]`, `[NumberFormat]`, `[FixedPoint]`, `[ColumnMajor]` | Specify integer (including dynamic runtime width via `nameof(member)`), float/normalized/scaled wire formats, and column-major matrices |
| **Strings & Sequences** | `[CharCount]`, `[RCharCount]`, `[WCharCountOf]`, `[StringByteCount]`, `[RStringByteCount]`, `[WStringByteCountOf]`, `[NullTerminated]`, `[TerminatedBy]`, `[ElementCount]`, `[RElementCount]`, `[WElementCountOf]`, `[SequenceByteCount]`, `[RSequenceByteCount]`, `[WSequenceByteCountOf]`, `[RUntilEof]`, `[UntilSentinel]`, `[UntilPredicate]`, `[Inner*]` | Control string/sequence counts, dynamic runtime count widths, EOF/sentinel termination, and jagged inner-dimension `[Inner*]` attributes |
| **Pointer Tables** | `[PointersToElements]`, `[PointersToElementsOrNull]`, `[RPointersToElements]`, `[RPointersToElementsOrNull]` | Serialize contiguous offset tables (fixed count or `[UntilSentinel]`) directly into element arrays/lists |
| **Pointers, Queues, & Scopes** | `[WPointerTo]`, `[WPointerToOrNull]`, `[RAtPointer]`, `[RAtPointerOrNull]`, `[WDeferTo]`, `[WEmitDeferredAtEnd]`, `[WEmitDeferredAt]`, `[BasePositionScope]`, `[WSizeOfBasePositionScope]`, `[ScopedSize]`, `[RScopedSize]`, `[RScopedToNextOffset]`, `[WSizeOfMember]`, `[WSizeOfStream]`, `[WChecksum]`, `[RPosition]`, `[SharedReference]` | Manage offsets (`Base`, `FromEnd`, `OffsetBias`, `SubtractBase`, `AddressMask`), deferred sections, base position scopes, scoped sub-reads, delayed sizes/checksums, and shared objects |

## Supported Attributes

Attributes are used when automatically generating code. Read-only attributes are prefixed with `R`, and write-only attributes with `W`.

### Alignment & Padding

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

#### SwitchOn / SwitchCase / SwitchDefault / SwitchOnElements / Chunks / ChunkCase / ChunkDefault

Reads and writes polymorphic interfaces/base classes, scalar/string/`KnownStruct` union targets, inline tag-prefixed sequences (`[SwitchOnElements]`), and tagged IFF/RIFF/PNG chunk loops (`[Chunks]` + `[ChunkCase]` + `[ChunkDefault]`).

- **On `Read`:** switches on the tag (or loops reading tags and optional sized windows until EOF / `EndTag`), instantiating matching containers or primitive/string/`Vector*` values and skipping unknown sized chunks (or capturing them via `[ChunkDefault]`).
- **On `Write`:** preserves the exact chunk ordering recorded in `Chunks`, updating external `[SwitchOn]` tags or emitting inline tags / chunk frames around each chunk entry in order.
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

### Custom Method Hooks, Transforms, Converters, & Validation

#### RLogic / WLogic / Transform / BinaryConverter / ValidateRange / Assert

- `[RLogic]` / `[WLogic]`: execute custom inline helper methods (`void Method(IBinaryReader br)` / `void Method(IBinaryWriter bw)`).
- `[Transform(typeof(T))]` / `[Transform<T>]`: wrap a container or member (such as compression or XOR obfuscation) in an `IBinaryTransform` (`Decode`/`Encode`) backed by symmetric `br.ScopedRead` / `bw.ScopedWrite` sub-streams.
- `[BinaryConverter(typeof(T))]` / `[BinaryConverter<T>]`: delegate any arbitrary property/field type to an `IBinaryConverter<T>`.
- `[ValidateRange(min, max)]` & `[Assert(nameof(Predicate))]`: emit inline `Asserts.True(...)` checks after reading and before writing (on both members and containers).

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

### Ignore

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

### Zero-Overhead Expectations & Constants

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

### Numbers, Matrices, & Enums

#### IntegerFormat

Specifies the integer wire representation (`IntegerType`, `typeof(T)`, `[IntegerFormat<T>]`, or a dynamic runtime member via `[IntegerFormat(nameof(TagSizeType))]`, including fixed sizes as well as `ULeb128`, `SLeb128`, and `Vlq`) for `bool`, `enum`, or integer conversions.

#### NumberFormat

Specifies a generalized binary number format (`NumberType`, `typeof(T)`, `[NumberFormat<T>]`, or dynamic `[NumberFormat(nameof(ComponentType))]`, including fixed integers, floating-point types, `UNorm8`/`SNorm8`/`UNorm16`/`SNorm16`, `Half`, `Int24`/`UInt24`, and `ULeb128`/`SLeb128`/`Vlq`) on numeric members and `Matrix*`/`Vector*` fields.

#### FixedPoint

Reads/writes signed or unsigned fixed-point numbers (`(signBits, integerBits, fractionBits)`) into `float`, `double`, or `float[]`/`List<float>` sequence members (with 64-bit backing integers supported).

#### ColumnMajor

Marks a `Matrix4x4` or `Matrix3x2` member so rows and columns are stored column-major (transposed automatically on `Read` and `Write`).

### Strings

#### CharCount / RCharCount / WCharCountOf

Designates a string member's character count via one of three forms (trailing nulls trimmed on read; `ReadString` counts characters rather than bytes):

1. **Constant character count** (`[CharCount(8)]`): reads/writes an exact character count (`bw.WriteStringWithExactCharCount`).
2. **Preceding count integer** (`[CharCount(IntegerType.Byte)]`, `[CharCount(typeof(byte))]`, or `[CharCount<byte>]`): reads/writes a character-count integer immediately before the string.
3. **Another member** (`[RCharCount(nameof(TextLength))]` + optional `[WCharCountOf(nameof(Text))]`): reads using another member's value and populates that member on `Write`.
4. **Encoded byte count** (`[StringByteCount]`, `[RStringByteCount(nameof(ByteLen))]`, `[WStringByteCountOf(nameof(Text))]`, including `LengthType = nameof(...)` for dynamic runtime widths): bounds strings by encoded byte length instead of character count.

```cs
[WCharCountOf(nameof(DynamicText))]
public byte TextLength { get; private set; }

[RCharCount(nameof(TextLength))]
public string DynamicText { get; set; } = "";

[CharCount(8)]
public string FixedText { get; set; } = "";

[CharCount<ushort>]
public string PrefixedText { get; set; } = "";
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
2. **Preceding count integer** (`[ElementCount<uint>]` / `[SequenceByteCount<uint>]` or `IntegerType` / `typeof(T)`): reads/writes the count immediately before the sequence.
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

- `[RUntilEof]`: reads elements continuously until the current reader or scoped read reaches EOF (`br.Eof`).
- `[UntilSentinel(sentinel, IncludeTerminator = false)]`: reads elements until `sentinel` is encountered. On `Write`:
  - When `IncludeTerminator = false` (default): writes all elements in the sequence and then automatically emits `sentinel` as the terminator.
  - When `IncludeTerminator = true`: the sentinel is stored in the sequence itself, so `Write` writes the sequence elements directly (asserting that the sequence ends with `sentinel`).
- `[UntilPredicate(nameof(IsEnd), IncludeTerminator = false, Terminator = nameof(CreateEnd))]`: reads until the predicate returns true; on `IBinaryConvertible` with `IncludeTerminator = false`, invokes `Terminator` to write the trailing sentinel entry.

```cs
[RUntilEof]
public byte[] TrailingBytes { get; set; } = [];

[UntilSentinel(0xFFFF)]
public ushort[] TerminatedIndices { get; set; } = [];
```

#### PointersToElements / PointersToElementsOrNull / RPointersToElements / RPointersToElementsOrNull

Serializes a contiguous pointer table directly over `T[]` or `List<T>` elements (containers including `IChildOf<T>`/`IIndexed`, primitives, known structs, or strings):

- **On `Read`:** reads `N` pointers and deserializes each element at its target offset (`br.ScopedReadAt(ptr, ...)`). With `*OrNull` (default `nullValue = 0`), matching pointers yield `null`.
- **On `Write`:** `[PointersToElements*]` writes `N` delayed pointer placeholders followed by element payloads either inline or inside a `[WDeferTo]` queue (`[RPointersToElements*]` skips writing the pointer table).
- **Relative bases & scaling:** supports optional `Base = ...`, `BaseQueue = "..."`, `SelfRelative = true`, and `BytesPerUnit`. Also supports `IntegerType`, `typeof(T)`, and generic `<T>` variants (`[PointersToElementsOrNull<ushort>(0xFFFF)]`).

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

### Pointers, Memory Layout, Scoped Reads, & Deferred Blocks

#### WPointerTo / WPointerToOrNull

Marks an integer member as a delayed write-time pointer holding the offset of another member (by default relative to stream start or enclosing `[BasePositionScope]`). `[WPointerToOrNull(nameof(Member), nullValue: 0)]` writes `nullValue` when `Member` is `null`.

Optional modes:
- `Base = nameof(Member)` (or a path like `nameof(Parent.DataStart)`): writes `targetPos - basePos`.
- `BaseQueue = "Data"`: writes `targetPos - queueStartPos`.
- `SelfRelative = true`: writes `targetPos - pointerFieldPos`.
- `OffsetBias = N` / `SubtractBase = true`: biases or subtracts base offsets in `Write` / `Read` calculations.
- `BytesPerUnit = N`: scales pointer units (must be divisible cleanly).

#### RAtPointer / RAtPointerOrNull

Temporarily seeks to a member pointer (`[RAtPointer(nameof(DataOffset))]`) or fixed constant offset (`[RAtPointer(0x20)]`) during `Read`, restoring `br.Position` afterward, without affecting `Write`. `[RAtPointerOrNull(nameof(DataOffset), nullValue: 0)]` assigns `null` when matched. Supports `Base = ...`, `FromEnd = true`, `OffsetBias`, `SubtractBase`, `AddressMask`, `SelfRelative = true`, and `BytesPerUnit`.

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

#### SharedReference

Deduplicates out-of-line class containers or strings by physical stream address on `Read` (reusing existing instances from `ReadContext`) and by reference identity on `Write` (emitting shared payloads once and aliasing `[WPointerTo*]` / `[PointersToElements*]` offsets).

#### WDeferTo / WEmitDeferredAtEnd / WEmitDeferredAt

Defers write-time serialization of out-of-line members into named queues, flushed either at the end of `Write` in `[WEmitDeferredAtEnd]` order (inside `[BasePositionScope]` and container endianness, before `[AlignEnd]`) or mid-container before a specific member/`[WLogic]` method via `[WEmitDeferredAt("queueName")]`.

- Child/element/`[SwitchCase]` containers can use `[WDeferTo]` to feed an ancestor's `[WEmitDeferredAtEnd]` / `[WEmitDeferredAt]` within the same `[BasePositionScope]` scope.
- Enforced both at compile time and at runtime inside `CompleteAndCopyTo`.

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

#### ScopedSize / RScopedSize / RScopedToNextOffset

Clamps `IBinaryReader` reads to a scoped read window (`br.ScopedRead(...)`, advancing past unread trailing bytes and bounding `[RUntilEof]`):

- `[ScopedSize<uint>(includedHeaderBytes: 0)]` (or `IntegerType` / `typeof(T)`): reads an immediate size prefix on `Read` and automatically measures/patches written bytes (`bw.ScopedWrite(...)`) on `Write`.
- `[ScopedSize(16)]`: clamps reads to `16` bytes on `Read`, and asserts the written payload is at most `16` bytes on `Write`, zero-padding any remainder (`ConstSize`).
- `[RScopedSize(nameof(PayloadSize), includedHeaderBytes: 0)]`: uses another member's value on `Read` (commonly paired with `[WSizeOfMember]`). Note `BytesPerUnit` and `IncludedHeaderBytes` are supported on `[ScopedSize]`, `[RScopedSize]`, `[WSizeOfMember]`, and `[WSizeOfStream]`.
- `[RScopedToNextOffset(nameof(NextOffset))]`: clamps `Read` to `NextOffset - CurrentPos` for chunk/entry tables without explicit size fields.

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

*Bundled `Schema.Types` (`Schema.Types.dll` in the `schema` package):* includes `FourCc`, `MagicChunk16/32/64<T>`, `SizedChunk16/32/64<T>`, `UnknownChunk`, `ISizedChunk<T>`, `IMagicChunk<T>`, `DosDateTime`, `UnixTimestamp32/64`, packed/unpacked color structs (`Argb32`, `Bgra32`, `Rgb24`, `Rgb565`, `Rgba32`, `Rgba4444`, `Rgba5551`, `Rgba1010102`), integer vectors (`Vector2/3/4i/s/us/b`), and row-major `Matrix3x3`/`Matrix3x4`/`Matrix4x3`.

### Text Schemas & Interface Generation

- `[TextSchema]` generates `ITextDeserializable` / `ITextSerializable` (`ITextConvertible`) implementations for structured text formats alongside `[BinarySchema]`.
- `[GenerateInterface]` automatically generates a read-only interface for `[BinarySchema]` / `[TextSchema]` types when you want decoupled abstractions over concrete schema models.

#### BasePositionScope

Applies `[BasePositionScope]` to a container class or struct so `PushBasePositionScope()` / `PopBasePositionScope()` wraps its serialization, making `[WPointerTo*]`, `[RAtPointer*]`, and alignment relative to that container's start rather than the outer stream start.

#### RPosition

Reads (`long` setter) or asserts (`long` getter-only) `br.Position` without consuming stream bytes.

#### WSizeOfMember / WSizeOfBasePositionScope / WSizeOfStream / WChecksum

Populates an integer member automatically at write time using delayed writes:

- `[WSizeOfMember(nameof(Member))]`: writes the serialized byte size of `Member` (with optional `BytesPerUnit` / `IncludedHeaderBytes`).
- `[WSizeOfBasePositionScope]`: writes the serialized byte size of the innermost enclosing `[BasePositionScope]` container (with optional `BytesPerUnit` / `IncludedHeaderBytes`).
- `[WSizeOfStream]`: writes the total serialized byte length of the enclosing stream.
- `[WChecksum(nameof(ComputeMethod), nameof(StartMember), EndMember = nameof(EndMember))]`: computes a checksum/hash over written bytes from `StartMember` through `EndMember` (or `StartMember`'s end when omitted) via `ReadOnlySpan<byte>` and patches the slot before flushing.

## Design-Time Documentation (`<remarks>`)

For every `[BinarySchema]` and `[BitFieldSchema]` type, Schema generates XML `<remarks>` documentation alongside partial `SCHEMA_SIZE` constants (for fixed-size types) so IDE tooltips display the exact binary layout at a glance:

- **Container header:** exact or minimum `Size` (`0x18 (24 bytes)` or `variable (min 0x10 / 16 bytes)`), `Endianness`, `BasePositionScope`, `Child of`, `Provides`, `Injects`, and `Emits queues`.
- **Sequential offsets:** hex offset (`0x00`, or `(indeterminate)` after variable fields), member name, byte size (retained even after indeterminate offsets), wire format (`U16 -> int`, `ASCII`, `Q1.7.8`), explicit `[Pad]` intervals (plus fill byte), deterministic `Align(K) (+M B)` inside `[BasePositionScope]`, `[Magic]`/`[AssertBytes]` byte counts, mid-stream `[EmitQueue]`, and relationship tags (`pointer -> ...`, `size -> ...`, `count -> ...`, `if ...`).
- **`Out-of-line:` section:** lists `[RAtPointer*]` and `[WDeferTo]` members with their pointer target, format, and destination queue.
- **`[BitFieldSchema]` documentation:** shows backing format, bit order, endianness, ordered bit ranges (`bit 0`, `bits 1..5`, `[PadBits]`), and zero-padded hex masks on both the struct and each generated partial property.
