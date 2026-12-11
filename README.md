# Schema

![GitHub](https://img.shields.io/github/license/MeltyPlayer/Schema)
[![Nuget](https://img.shields.io/nuget/v/schema)](https://www.nuget.org/packages/schema)
![Nuget](https://img.shields.io/nuget/dt/schema)
![Unit tests](https://github.com/MeltyPlayer/Schema/actions/workflows/dotnet.yml/badge.svg)
[![Coverage Status](https://coveralls.io/repos/github/MeltyPlayer/Schema/badge.svg?service=github)](https://coveralls.io/github/MeltyPlayer/Schema)

## Overview

Library for serializing C# types to/from binary. Provides a Roslyn generator that automatically implements read/write logic.

**Warning: The design of this library is still in flux, so anticipate making changes when upgrading to future versions.**

## Credits

- [@connorhaigh](https://github.com/connorhaigh), whose [SubstreamSharp](https://github.com/connorhaigh/SubstreamSharp) library was pulled in for reading substreams.
- [@jefffhaynes](https://github.com/jefffhaynes), whose [BinarySerializer](https://github.com/jefffhaynes/BinarySerializer) attribute library inspired the schema attributes for configuring how binary data is read.
- [@Kermalis](https://github.com/Kermalis), whose [EndianBinaryIO](https://github.com/Kermalis/EndianBinaryIO) library inspired [Span](https://learn.microsoft.com/en-us/archive/msdn-magazine/2018/january/csharp-all-about-span-exploring-a-new-net-mainstay)-based performance improvements.
- [@Sergio0694](https://github.com/Sergio0694), whose [BinaryPack](https://github.com/Sergio0694/BinaryPack) generator inspired the schema source generator used to generate read/write methods.

## Usage

### Implementing binary schema classes

To write a binary schema class, you must first have it implement the `IBinarySerializable` or `IBinaryDeserializable` interfaces (or `IBinaryConvertible` if you need both).

Then, based on how complicated your schema class is, you can either choose to automatically or manually implement `Read()`/`Write()` methods.

#### Automatically

For most schema classes, you should be able to use the automatic code generator.

All you have to do is annotate the schema class with the `[BinarySchema]` attribute and mark it as `partial`; this will flag to the generator that it should implement `Read`/`Write` methods for this class.
It will then look into all fields/properties in the schema class, and attempt to implement read/write logic in the same order that the fields/properties appear.

Any nested schema classes will be automatically read/written as expected.

Some types require additional attributes in order to clarify any ambiguity.
For example, booleans require `[IntegerFormat(SchemaIntegerType.###)]` to know what type of integer to read, which it will then compare to 0.

Any readonly primitives will be treated as assertions, which is useful for validating things like magic text or padding.

#### Manually

For schema classes with custom logic (such as decompression or custom checksums), you can either annotate helper methods with `[RLogic]` / `[WLogic]` inside a `[BinarySchema]` type, or implement `Read(IBinaryReader br)` and/or `Write(IBinaryWriter bw)` manually.

The `SchemaBinaryReader` and `SchemaBinaryWriter` classes provide many helpful methods for reading/writing a number of different primitive formats, including basic ones such as `byte`/`int`/`float`, variable-length integers (`ULeb128`, `SLeb128`, `Vlq`), `Int128`/`UInt128`/`decimal`, as well as specialized formats such as `Half` (two-byte float), `Int24`/`UInt24`, fixed-point numbers, and `Un8`/`Sn8`/`Un16`/`Sn16` normalized floats (including bulk `ReadHalves`/`WriteHalves`, `ReadNullTerminatedString`/`WriteNullTerminatedString`, transposed `ReadMatrix3x2Transposed`/`WriteMatrix3x2Transposed`, non-advancing `Peek*`/`TryPeek*`, `TryRead*`, streaming `ScopedRead(Stream, ...)`, `CancellationToken` async APIs, and `WriteComputedFixup` with `CreateLabel`/`MarkLabel`).

Similar to the automatic process, you can nest schema classes and manually read/write them by calling their `Read()`/`Write()` methods.
This allows you to automatically generate most structures while isolating custom logic cleanly.

### How to use a binary schema class

To convert a given schema class to or from binary, simply instantiate a `SchemaBinaryReader` or `SchemaBinaryWriter` and pass it into the corresponding `Read()` or `Write()` methods in the schema class.

### Supported Attributes

The following attributes are currently supported in this library **when automatically generating code**. Some attributes are only used at read or write time—these are prefixed with an `R` or `W` respectively.

**Warning: These names are not final, so they may change in future versions.**

#### Alignment & Padding

##### AlignStart / AlignEnd

`[AlignStart]` specifies how a field or property's offset (relative to the start of the stream or enclosing `[PositionOrigin]`) should be aligned before reading/writing, and `[AlignEnd]` specifies trailing alignment after a field/property or at the end of a container class/struct. Both accept either a constant alignment or another integer member (`nameof(...)`). If misaligned, `SchemaBinaryReader`/`SchemaBinaryWriter` automatically skips or zero-pads the remaining alignment bytes.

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

##### PadStart / PadEnd

Skips a fixed number of bytes before (`[PadStart]`) or after (`[PadEnd]`) a field/property—or at the end of a container with `[PadEnd]` (`br.Position += count;` on read, `bw.WriteZeros(count);` / optional `FillByte = 0xFF` fill byte on write)—without declaring a dummy backing field. Padded byte counts are included in `SCHEMA_SIZE` and offset remarks. Both `[AlignStart]` and `[AlignEnd]` also accept `FillByte`.

```cs
[BinarySchema]
[PadEnd(4)]
public partial class PaddedHeader : IBinaryConvertible {
  public ushort Magic { get; set; }

  [PadStart(6)]
  [PadEnd(2)]
  public uint PayloadOffset { get; set; }
}
```

#### Endianness

Forces a type, field, or property to be read/written with a given [endianness](https://en.wikipedia.org/wiki/Endianness) (`Endianness.BigEndian` or `Endianness.LittleEndian`). Tracked via a stack within `SchemaBinaryReader`/`SchemaBinaryWriter`. If unspecified, uses whatever endianness was last specified in the stack (or the system endianness by default).

```cs
[BinarySchema]
[Endianness(Endianness.BigEndian)]
public partial class BigEndianType : IBinaryConvertible {
  public uint BigEndianValue { get; set; }

  [Endianness(Endianness.LittleEndian)]
  public int LittleEndianProperty { get; set; }
}
```

#### Conditionals

##### If / RIf / RIfNot / RIfFlag / WHasValue

Marks that a nullable field or property is only read/written when a condition is true:

1. **Immediate boolean flag** (`[If(SchemaIntegerType)]`): reads/writes a boolean integer immediately before the member (`this.Value != null` on write).
2. **Boolean or negated member** (`[RIf(nameof(HasValue))]`, `[RIfNot(nameof(OmitValue))]`): reads the member when the flag is true/false (clears to `null` otherwise).
3. **Bitmask/enum flag check** (`[RIfFlag(nameof(Flags), MyFlags.HasExtra)]`): reads the member when `(Flags & MyFlags.HasExtra) != 0`.
4. **Comparison against a member** (`[RIf(nameof(Version), IfCompare.GreaterOrEqual, 2)]`): supports `Equal`, `NotEqual`, `Less`, `LessOrEqual`, `Greater`, and `GreaterOrEqual` on numbers, chars, bools, and enums.
5. **Write presence flag** (`[WHasValue(nameof(ConditionalMember))]`): pairs with `[RIf]` to automatically write `1`/`true` when non-null and `0`/`false` when `null`.

```cs
[WHasValue(nameof(ConditionalFromMember))]
public byte HasValue { get; private set; }

[IntegerFormat(SchemaIntegerType.Byte)]
public bool OmitTag { get; private set; }

public uint ModeFlags { get; private set; }
public ushort Version { get; private set; }

[RIf(nameof(HasValue), IfCompare.NotEqual, 0)]
public int? ConditionalFromMember { get; set; }

[RIfNot(nameof(OmitTag))]
public short? OptionalTag { get; set; }

[RIfFlag(nameof(ModeFlags), 0x4u)]
public byte? ExtraFlagByte { get; set; }

[RIf(nameof(Version), IfCompare.GreaterOrEqual, 2)]
public uint? SinceV2 { get; set; }

[If(SchemaIntegerType.UInt32)]
public ushort? ConditionalWithImmediateFlag { get; set; }
```

#### Discriminated Unions

##### SwitchOn / SwitchCase / SwitchDefault

Reads and writes polymorphic interface/base-class members based on a tag field or property (`tagMemberName`, including dotted sub-paths such as `nameof(Header) + "." + nameof(Header.Kind)`). Every `[SwitchCase]` tag constant must match the non-nullable type of the `[SwitchOn]` member, and `[SwitchDefault(typeof(FallbackType))]` (or `[SwitchDefault(null)]`) handles unmatched tags on read/write.

- **On `Read`:** switches on the tag, instantiates the matching `targetType` (wiring `IChildOf<T>.Parent` if applicable) or assigns `null` when `targetType` is `null`.
- **On `Write`:** automatically updates the tag member at the start of `Write` from the union member's runtime type (preserving an already-matching tag when multiple tags map to the same type), then writes the union payload.

```cs
public interface ISection : IBinaryConvertible;

[BinarySchema]
public partial class TaggedContainer : IBinaryConvertible {
  [CharCount(4)]
  public string Magic { get; private set; } = "";

  [SwitchOn(nameof(Magic))]
  [SwitchCase("IMGE", typeof(ImageSection))]
  [SwitchCase("SOND", typeof(SoundSection))]
  [SwitchCase("NONE", null)]
  public ISection? Section { get; set; }
}
```

#### Custom Method Hooks

##### RLogic / WLogic

Marks partial/helper methods with `[RLogic]` (`void Method(IBinaryReader br)`) or `[WLogic]` (`void Method(IBinaryWriter bw)`) so custom serialization steps execute inline at their declaration position inside generated `Read` or `Write`.

```cs
[BinarySchema]
public partial class CustomChunk : IBinaryConvertible {
  public uint RawValue { get; set; }

  [RLogic]
  private void OnRead(IBinaryReader br) {
    // Runs only during Read(IBinaryReader br)
  }

  [WLogic]
  private void OnWrite(IBinaryWriter bw) {
    // Runs only during Write(IBinaryWriter bw)
  }
}
```

#### Parent & Index Pseudo-Attributes

##### IChildOf&lt;TParent&gt;

Marks a type as a child of `TParent` (class, abstract base class, or interface) and automatically passes `this` to `Parent` before reading or writing (both for direct members and element/union items).

```cs
[BinarySchema]
public partial class ParentType : IBinaryConvertible {
  [IntegerFormat(SchemaIntegerType.Byte)]
  public bool ChildHasSomeField { get; set; }

  public ChildType Child { get; } = new();
}

[BinarySchema]
public partial class ChildType : IBinaryConvertible, IChildOf<ParentType> {
  // Automatically skipped while reading/writing.
  public ParentType Parent { get; set; } = null!;

  [Ignore]
  private bool HasSomeField => this.Parent.ChildHasSomeField;

  [RIf(nameof(HasSomeField))]
  public int? SomeField { get; set; }
}
```

##### ProvideFromContext / InjectIntoContext

Zero-hop ancestor context injection across arbitrary nesting depths without chaining `Parent.Parent` properties (crosses `[PositionOrigin]` boundaries and preserves deferred `[WDeferWithin]` writes):

- `[ProvideFromContext]` (or `[ProvideFromContext(typeof(IExported))]`): on a container class, exposes `this` for the duration of `Read`/`Write`; on a member (including `[Ignore]` computed properties), exposes that member's value to subsequent sibling members and their descendants.
- `[InjectIntoContext]`: injects the nearest matching provided instance (or `null` when nullable `T?`, allowing optional or caller-provided values via `br.PushProvided(...)`). Checked at compile time against ancestor providers.

```cs
public interface IVersionHeader {
  byte Version { get; }
}

[BinarySchema]
[ProvideFromContext]
public partial class FileRoot : IBinaryConvertible, IVersionHeader {
  public byte Version { get; set; }
  public NestedGroup Group { get; } = new();
}

[BinarySchema]
public partial class LeafBlock : IBinaryConvertible {
  [InjectIntoContext]
  private IVersionHeader header_ = null!;

  [Ignore]
  private bool HasExtra => this.header_.Version >= 2;

  [RIf(nameof(HasExtra))]
  public uint? Extra { get; set; }
}
```

##### IIndexed

When an element type implements `IIndexed`, Schema automatically sets `e.Index = i` on each element during both `Read` and `Write`, and automatically skips the `Index` property from binary serialization.

```cs
[BinarySchema]
public partial class IndexedEntry : IBinaryConvertible, IIndexed {
  public int Index { get; set; }
  public uint Value { get; set; }
}
```

#### Ignore

Designates that a field or property should be ignored during reading/writing.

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
  "IMGE" => MagicType.IMAGE,
  "SOND" => MagicType.SOUND,
  "TEXT" => MagicType.TEXT,
};
```

#### Zero-Overhead Expectations & Constants

##### Magic / AssertBytes / Const Members

- `[Magic("TEXT")]` (supports optional `StringEncodingType` and `NullTerminated = true`) and `[AssertBytes(0x01, 0x02, ...)]` on a container type—or on a member—validate expected magic bytes on `Read` and emit them on `Write` with zero instance fields.
- `const` primitive/string fields on `[BinarySchema]` containers are likewise asserted on `Read`, emitted on `Write`, and folded into `SCHEMA_SIZE`.

```cs
[BinarySchema]
[Magic("CHNK")]
public partial class ChunkEnvelope : IBinaryConvertible {
  private const ushort FormatVersion = 1;
  public uint Payload { get; set; }
}
```

#### Bit Fields

##### BitField / Bits / PadBits

Generates zero-allocation bit-packed `partial struct` types backed by an unsigned `RawValue` (`SchemaIntegerType.Byte`, `UInt16`, `UInt24`, `UInt32`, `UInt64`) with `BitOrder.LsbFirst` (default) or `BitOrder.MsbFirst`, compile-time bit-budget validation (`AllowUnusedBits = true` to opt out of full width fill), `[PadBits(n)]` gaps, sign extension for signed members, `bool` 1-bit flags, and enums:

```cs
[BitField(SchemaIntegerType.UInt16)]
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

#### Numbers, Matrices, & Enums

##### IntegerFormat

Specifies the integer representation (`SchemaIntegerType`, including fixed sizes as well as variable-length `ULeb128`, `SLeb128`, and `Vlq`) used when serializing `bool`, `enum`, or converted integer values.

##### NumberFormat

Specifies a generalized binary number format (`SchemaNumberType`, including normalized integers `UNorm8`/`SNorm8`/`UNorm16`/`SNorm16`, `Half`, `Int24`/`UInt24`, `ULeb128`/`SLeb128`/`Vlq`, `Int128`/`UInt128`, and `Decimal`) for a numeric field or property.

##### FixedPoint

Reads/writes signed or unsigned fixed-point numbers (`(signBits, integerBits, fractionBits)`) into `float`, `double`, or `float[]`/`List<float>` sequence members (with 64-bit precision supported).

##### ColumnMajor

Marks a `Matrix4x4` or `Matrix3x2` field/property so rows/columns are transposed automatically on both `Read` and `Write`.

#### Strings

##### CharCount / RCharCount / WCharCountOf

Designates the character count of a string field or property via one of three cases (trailing null terminators are trimmed on read, and `ReadString` counts characters rather than bytes):

1. **Constant character count** (`[CharCount(8)]`): reads/writes an exact character count.
2. **Preceding count integer** (`[CharCount(SchemaIntegerType.Byte)]`): reads/writes a character-count integer immediately before the string.
3. **Another member** (`[RCharCount(nameof(TextLength))]` + optional `[WCharCountOf(nameof(Text))]`): reads using another member's character count and automatically populates that member when writing.

```cs
[WCharCountOf(nameof(DynamicText))]
public byte TextLength { get; private set; }

[RCharCount(nameof(TextLength))]
public string DynamicText { get; set; } = "";

[CharCount(8)]
public string FixedText { get; set; } = "";

[CharCount(SchemaIntegerType.UInt16)]
public string PrefixedText { get; set; } = "";
```

##### NullTerminated / TerminatedBy

- `[NullTerminated]`: reads until `'\0'` (`br.ReadNullTerminatedString(...)`) and appends `'\0'` when writing (`bw.WriteNullTerminatedString(...)`).
- `[TerminatedBy(';')]`: reads until a custom terminator character (`br.ReadUpTo(...)`) and writes the string followed by that terminator.

```cs
[NullTerminated]
public string Text { get; set; } = "";

[TerminatedBy(';')]
public string SemiColonDelimited { get; set; } = "";
```

##### StringEncoding

Configures the character encoding (`StringEncodingType`: `Ascii`, `Utf8`, `Utf16`, `Utf32`, `ShiftJis`, `Latin1`, `Windows1252`) for a string member or inline string sequence (`string[]`, `List<string>`, `ImmutableArray<string>`, etc.).

```cs
[StringEncoding(StringEncodingType.ShiftJis)]
[NullTerminated]
public string JapaneseTitle { get; set; } = "";
```

#### Elements & Sequences

*Note: Arrays (`T[]`, `T[,]`, `T[][]`), `Memory<T>`, `ReadOnlyMemory<T>`, `List<T>`, `ImmutableArray<T>`, inline `string` sequences, and custom collections implementing `IElements<,>`, `IConstLengthElements<,>`, or `IReadOnlyElements<,>` are all supported.*

##### ElementCount / RElementCount / WElementCountOf / ByteLength / RByteLength / WByteLengthOf

Specifies how an array, memory, or list's element count (or byte length) is obtained:

1. **Constant count** (`[ElementCount(4)]` / `[ByteLength(16)]`): fixed element count or byte length (unless the collection is already fixed-length/readonly).
2. **Preceding count integer** (`[ElementCount(SchemaIntegerType.UInt32)]` / `[ByteLength(SchemaIntegerType.UInt32)]`): reads/writes the count or byte length immediately before elements.
3. **Another member** (`[RElementCount(nameof(ItemCount))]` + `[WElementCountOf(nameof(Items))]`, or `[RByteLength(nameof(ByteCount))]` + `[WByteLengthOf(nameof(Items))]`): reads count/byte length from another member and writes it automatically when serializing.

```cs
[WElementCountOf(nameof(Items))]
public uint ItemCount { get; private set; }

[RElementCount(nameof(ItemCount))]
public ushort[] Items { get; set; } = [];

[ElementCount(4)]
public byte[] FourBytes { get; set; } = [];

[ElementCount(SchemaIntegerType.UInt16)]
public List<float> PrefixedFloats { get; } = [];
```

##### RUntilEof / UntilSentinel / UntilPredicate

- `[RUntilEof]`: reads elements continuously until the current reader/scoped read reaches EOF (`br.Eof`).
- `[UntilSentinel(sentinel, IncludeTerminator = false)]`: reads/writes elements until a matching primitive/enum sentinel value is encountered.
- `[UntilPredicate(nameof(IsEnd), IncludeTerminator = false, Terminator = nameof(CreateEnd))]`: reads until the predicate returns true; on `IBinaryConvertible` with `IncludeTerminator = false`, also writes `Terminator`.

```cs
[RUntilEof]
public byte[] TrailingBytes { get; set; } = [];

[UntilSentinel(0xFFFF)]
public ushort[] TerminatedIndices { get; set; } = [];
```

##### PointersToElements / PointersToElementsOrNull / RPointersToElements / RPointersToElementsOrNull

Serializes a contiguous pointer table directly over `T[]` or `List<T>` elements (containers including `IChildOf<T>`/`IIndexed`, primitives, known structs, or strings) without wrapper objects:

- **On `Read`:** reads `N` pointers (according to the element count) and deserializes each non-null element with `br.ScopedReadAt(ptr, ...)`. With `[PointersToElementsOrNull]` / `[RPointersToElementsOrNull]` (default `nullValue = 0`), matching pointers yield `null`.
- **On `Write`:** `[PointersToElements]` / `[PointersToElementsOrNull]` emits `N` delayed pointer placeholders and writes the element payloads either inline after the table or deferred into a `[WDeferWithin]` block (`[RPointersToElements]` / `[RPointersToElementsOrNull]` skips writing the pointer table itself).
- **Relative bases:** Supports optional `Base = ...`, `BaseQueue = "..."` (write-side deferred block start origin), and `SelfRelative = true` (relative to each pointer slot's own position).

```cs
[BinarySchema]
[WEmitDeferredAtEnd("Strings")]
public partial class StringTable : IBinaryConvertible {
  [ElementCount(SchemaIntegerType.UInt32)]
  [PointersToElementsOrNull(SchemaIntegerType.UInt32)]
  [NullTerminated]
  [WDeferWithin("Strings")]
  public string?[] Names { get; set; } = [];
}
```

#### Pointers, Memory Layout, Scoped Reads, & Deferred Blocks

##### WPointerTo / WPointerToOrNull

Marks an integer field/property as a delayed write-time pointer holding the offset of another member (by default relative to stream start or enclosing `[PositionOrigin]`). `[WPointerToOrNull(nameof(Member), nullValue: 0)]` writes `nullValue` when the target member is `null`.

Optional relative-base modes (mutually exclusive):
- `Base = nameof(Member)` (or a member path such as `nameof(Parent.DataStart)`): writes `targetPos - basePos`.
- `BaseQueue = "Data"`: writes `targetPos - queueStartPos` (where `"Data"` is emitted via `[WEmitDeferredAtEnd("Data")]` in scope).
- `SelfRelative = true`: writes `targetPos - pointerFieldPos`.

##### RAtPointer / RAtPointerOrNull

Jumps temporarily (`var tmp = br.Position; ... br.Position = tmp;`) to read a member at a given member pointer (`[RAtPointer(nameof(DataOffset))]`) or fixed constant offset (`[RAtPointer(0x20)]`) during `Read`, without affecting `Write`. `[RAtPointerOrNull(nameof(DataOffset), nullValue: 0)]` checks the raw pointer against `nullValue` and assigns `null` instead of seeking when matched.

Optional relative-base modes (mutually exclusive):
- `Base = nameof(DataStart)` (or a path through `[ProvideFromContext]`/`[InjectIntoContext]`, e.g., `nameof(offsets_) + "." + nameof(IWorldOffsets.MainDataOffset)` paired with `[RPosition]`): seeks to `baseOffset + rawOffset`.
- `SelfRelative = true`: seeks relative to the offset field's own read position (`offsetFieldPos + rawOffset`), or relative to the current read position for constant offsets.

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

##### SharedReference

Marks an out-of-line reference member (`[RAtPointer]`, `[RAtPointerOrNull]`, `[WDeferWithin]`) or pointer-table sequence (`[PointersToElements*]`, `[RPointersToElements*]`) holding class containers or strings so shared references are deduplicated by physical stream address on `Read` and by reference identity on `Write`:

- **On `Read`:** looks up `(br.GetAbsolutePosition(), typeof(T))` in `ReadContext`; hits reuse the existing instance instead of allocating and reading again (safe across `[PositionOrigin]` boundaries).
- **On `Write`:** tracks written object references by reference equality in `WriteContext`; repeated references emit their payload once and alias all `[WPointerTo*]` / `[PointersToElements*]` offsets to the first instance's position.

##### WDeferWithin / WEmitDeferredAtEnd / WEmitDeferredAt

Defers write-time serialization of out-of-line members (or `[PointersToElements]` payloads) into named queues managed by `IBinaryWriter`'s write context, flushed either at the end of `Write` in `[WEmitDeferredAtEnd]` order (inside `[PositionOrigin]` and container `[Endianness]`, before `[AlignEnd]`) or mid-container immediately before a specific member/`[WLogic]` method via `[WEmitDeferredAt("queueName")]` (ideal before trailing footers or checksums).

- Child/element/`[SwitchCase]` containers can use `[WDeferWithin]` to feed an enclosing parent's `[WEmitDeferredAtEnd]` / `[WEmitDeferredAt]` within the same position origin.
- Both compile-time graph validation and a runtime check in `CompleteAndCopyTo` enforce that every `[WDeferWithin]` has a matching flush in scope and no member defers after `[WEmitDeferredAt]`.

```cs
[BinarySchema]
[PositionOrigin]
[WEmitDeferredAtEnd("Data")]
[WEmitDeferredAtEnd("Strings")]
public partial class SectionedArchive : IBinaryConvertible {
  [WPointerTo(nameof(Name))]
  public uint NameOffset { get; private set; }

  [WPointerTo(nameof(Payload))]
  public uint PayloadOffset { get; private set; }

  [RAtPointer(nameof(NameOffset))]
  [NullTerminated]
  [WDeferWithin("Strings")]
  public string Name { get; set; } = "";

  [RAtPointer(nameof(PayloadOffset))]
  [WDeferWithin("Data")]
  public byte[] Payload { get; set; } = [];
}
```

##### ScopedSize / RScopedSize

Clamps `IBinaryReader` reads to a scoped read window (`br.ScopedRead(...)`, advancing cleanly past any unread trailing bytes and bounding `[RUntilEof]`), and on `Write` automatically measures `ImmediateValue` blocks via `bw.ScopedWrite(...)`:

- `[ScopedSize(SchemaIntegerType.UInt32, BytesPerUnit = 1, IncludedHeaderBytes = 0)]`: reads/writes an immediate size prefix around the member payload (`BytesPerUnit` scales stored units such as 4-byte words; `IncludedHeaderBytes` subtracts/adds a fixed header byte count included in the stored size, e.g., `IncludedHeaderBytes = 8`).
- `[ScopedSize(16)]`: reads a fixed-size `16`-byte scoped read window.
- `[RScopedSize(nameof(PayloadSize), BytesPerUnit = 1, IncludedHeaderBytes = 0)]`: uses another member's value on read (commonly paired with `[WSizeOfMember]`). Note `BytesPerUnit` and `IncludedHeaderBytes` are also supported on `[WSizeOfMember]` and `[WSizeOfStream]`, and `BytesPerUnit` on pointer attributes.

```cs
[BinarySchema]
public partial class SizedChunk : IBinaryConvertible {
  [WSizeOfMember(nameof(ExplicitBody))]
  public uint ExplicitSize { get; private set; }

  [RScopedSize(nameof(ExplicitSize))]
  public Payload ExplicitBody { get; } = new();

  [ScopedSize(SchemaIntegerType.UInt32)]
  public Payload ImmediateBody { get; } = new();
}
```

##### PositionOrigin

Applies `[PositionOrigin]` to a class or struct so `PushPositionScope()` / `PopPositionScope()` wraps all member reads/writes, making offsets and `[WPointerTo]` pointers relative to the start of that container rather than the start of the entire stream.

##### RPosition

Reads (`long` setter) or asserts (`long` getter-only) the current `br.Position` without consuming stream bytes.

##### WSizeOfMember / WSizeOfStream

Populates an integer member automatically at write time using delayed writes:

- `[WSizeOfMember(nameof(Member))]`: writes the serialized byte size of `Member` (also works with `[RScopedSize]`).
- `[WSizeOfStream]`: writes the total serialized byte length of the enclosing stream.
