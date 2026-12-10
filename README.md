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

For schema classes with custom logic (such as decompression or custom checksums), you can either annotate helper methods with `[ReadLogic]` / `[WriteLogic]` inside a `[BinarySchema]` type, or implement `Read(IBinaryReader br)` and/or `Write(IBinaryWriter bw)` manually.

The `SchemaBinaryReader` and `SchemaBinaryWriter` classes provide many helpful methods for reading/writing a number of different primitive formats, including basic ones such as `byte`/`int`/`float`, as well as specialized formats such as `Half` (two-byte float), `Int24`/`UInt24`, fixed-point numbers, and `Un8`/`Sn8`/`Un16`/`Sn16` normalized floats.

Similar to the automatic process, you can nest schema classes and manually read/write them by calling their `Read()`/`Write()` methods.
This allows you to automatically generate most structures while isolating custom logic cleanly.

### How to use a binary schema class

To convert a given schema class to or from binary, simply instantiate a `SchemaBinaryReader` or `SchemaBinaryWriter` and pass it into the corresponding `Read()` or `Write()` methods in the schema class.

### Supported Attributes

The following attributes are currently supported in this library **when automatically generating code**. Some attributes are only used at read or write time—these are prefixed with an `R` or `W` respectively.

**Warning: These names are not final, so they may change in future versions.**

#### Alignment & Padding

##### AlignStart / AlignEnd

`[AlignStart]` specifies how a field or property's offset (relative to the start of the stream) should be aligned before reading/writing, and `[AlignEnd]` specifies trailing alignment at the end of a container class/struct. If misaligned, `SchemaBinaryReader`/`SchemaBinaryWriter` automatically skips or zero-pads the remaining alignment bytes.

```cs
[BinarySchema]
[AlignEnd(16)]
public partial class AlignedStruct : IBinaryConvertible {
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

##### PadStart

Skips a fixed number of bytes before a field or property (`br.Position += count;` on read, `bw.WriteZeros(count);` on write) without declaring a dummy backing field. Padded byte counts are included in `SCHEMA_SIZE` and offset remarks.

```cs
[BinarySchema]
public partial class PaddedHeader : IBinaryConvertible {
  public ushort Magic { get; set; }

  [PadStart(6)]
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

##### If / RIf

Marks that a nullable field or property is only read/written when a condition is true:

1. **Immediate boolean flag** (`[If(SchemaIntegerType)]`): reads/writes a boolean integer immediately before the member (`this.Value != null` on write).
2. **Another boolean member** (`[RIf(nameof(HasValue))]`): reads the member when `HasValue` is true (clears to `null` otherwise), and writes it when non-null.

```cs
[IntegerFormat(SchemaIntegerType.BYTE)]
public bool HasValue { get; set; }

[RIf(nameof(this.HasValue))]
public int? ConditionalFromMember { get; set; }

[If(SchemaIntegerType.UINT32)]
public ushort? ConditionalWithImmediateFlag { get; set; }
```

#### Discriminated Unions

##### SwitchOn / UnionCase

Reads and writes polymorphic interface/base-class members based on a tag field or property (`tagMemberName`, including dotted sub-paths such as `nameof(Header) + "." + nameof(Header.Kind)`).

- **On `Read`:** switches on the tag, instantiates the matching `targetType` (wiring `IChildOf<T>.Parent` if applicable) or assigns `null` when `targetType` is `null`.
- **On `Write`:** automatically updates the tag member at the start of `Write` from the union member's runtime type (preserving an already-matching tag when multiple tags map to the same type), then writes the union payload.

```cs
public interface ISection : IBinaryConvertible;

[BinarySchema]
public partial class TaggedContainer : IBinaryConvertible {
  [StringLength(4)]
  public string Magic { get; private set; } = "";

  [SwitchOn(nameof(Magic))]
  [UnionCase("IMGE", typeof(ImageSection))]
  [UnionCase("SOND", typeof(SoundSection))]
  [UnionCase("NONE", null)]
  public ISection? Section { get; set; }
}
```

#### Custom Method Hooks

##### ReadLogic / WriteLogic

Marks partial/helper methods with `[ReadLogic]` (`void Method(IBinaryReader br)`) or `[WriteLogic]` (`void Method(IBinaryWriter bw)`) so custom serialization steps execute inline at their declaration position inside generated `Read` or `Write`.

```cs
[BinarySchema]
public partial class CustomChunk : IBinaryConvertible {
  public uint RawValue { get; set; }

  [ReadLogic]
  private void OnRead(IBinaryReader br) {
    // Runs only during Read(IBinaryReader br)
  }

  [WriteLogic]
  private void OnWrite(IBinaryWriter bw) {
    // Runs only during Write(IBinaryWriter bw)
  }
}
```

#### Parent & Index Pseudo-Attributes

##### IChildOf&lt;TParent&gt;

Marks a type as a child of `TParent` (class, abstract base class, or interface) and automatically passes `this` to `Parent` before reading or writing (both for direct members and sequence/union elements).

```cs
[BinarySchema]
public partial class ParentType : IBinaryConvertible {
  [IntegerFormat(SchemaIntegerType.BYTE)]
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

##### Provide / Inject

Zero-hop ancestor dependency injection across arbitrary nesting depths without chaining `Parent.Parent` properties (crosses `[LocalPositions]` boundaries and preserves deferred `[WAddToSection]` writes):

- `[Provide]` (or `[Provide(typeof(IExported))]`): on a container class, exposes `this` for the duration of `Read`/`Write`; on a member (including `[Ignore]` computed properties), exposes that member's value to subsequent sibling members and their descendants.
- `[Inject]`: injects the nearest matching provided instance (or `null` when nullable `T?`, allowing optional or caller-provided values via `br.PushProvided(...)`). Checked at compile time against ancestor providers.

```cs
public interface IVersionHeader {
  byte Version { get; }
}

[BinarySchema]
[Provide]
public partial class FileRoot : IBinaryConvertible, IVersionHeader {
  public byte Version { get; set; }
  public NestedGroup Group { get; } = new();
}

[BinarySchema]
public partial class LeafBlock : IBinaryConvertible {
  [Inject]
  private IVersionHeader header_ = null!;

  [Ignore]
  private bool HasExtra => this.header_.Version >= 2;

  [RIf(nameof(HasExtra))]
  public uint? Extra { get; set; }
}
```

##### IIndexed

When a sequence's element type implements `IIndexed`, Schema automatically sets `e.Index = i` on each element during both `Read` and `Write`, and automatically skips the `Index` property from binary serialization.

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

[StringLength(4)]
public string Magic { get; set; } = "";

[Ignore]
public MagicType Type => this.Magic switch {
  "IMGE" => MagicType.IMAGE,
  "SOND" => MagicType.SOUND,
  "TEXT" => MagicType.TEXT,
};
```

#### Numbers & Enums

##### IntegerFormat

Specifies the integer representation (`SchemaIntegerType`) used when serializing `bool`, `enum`, or converted integer values.

```cs
[IntegerFormat(SchemaIntegerType.BYTE)]
public bool Flag { get; set; }

[IntegerFormat(SchemaIntegerType.UINT16)]
public MyEnum EnumValue { get; set; }
```

##### NumberFormat

Specifies a generalized binary number format (`SchemaNumberType`, such as normalized integers `UN8`/`SN8`/`UN16`/`SN16`, 16-bit `HALF`, or 24-bit `INT24`/`UINT24`) for a numeric field or property.

```cs
[NumberFormat(SchemaNumberType.UN16)]
public float NormalizedWeight { get; set; }

[NumberFormat(SchemaNumberType.HALF)]
public float HalfPrecisionValue { get; set; }
```

##### FixedPoint

Reads/writes signed or unsigned fixed-point numbers (`(signBits, integerBits, fractionBits)`) into `float` or `double` members.

```cs
[FixedPoint(1, 3, 12)]
public float FixedValue { get; set; }
```

#### Strings

##### StringLength / RStringLength / WLengthOfString

Designates the length of a string field or property via one of three cases (trailing null terminators are trimmed on read):

1. **Constant length** (`[StringLength(8)]`): reads/writes an exact byte length.
2. **Preceding length integer** (`[StringLength(SchemaIntegerType.BYTE)]`): reads/writes a length integer immediately before the string bytes.
3. **Another member** (`[RStringLength(nameof(TextLength))]` + optional `[WLengthOfString(nameof(Text))]`): reads using another member's value and automatically populates that length member when writing.

```cs
[WLengthOfString(nameof(DynamicText))]
public byte TextLength { get; private set; }

[RStringLength(nameof(TextLength))]
public string DynamicText { get; set; } = "";

[StringLength(8)]
public string FixedText { get; set; } = "";

[StringLength(SchemaIntegerType.UINT16)]
public string PrefixedText { get; set; } = "";
```

##### NullTerminated

Reads until a null terminator is reached and appends a null terminator when writing.

```cs
[NullTerminated]
public string Text { get; set; } = "";
```

##### StringEncoding

Configures the character encoding (`StringEncodingType`: `ASCII`, `UTF8`, `UTF16`, `UTF32`, `SHIFT_JIS`) for a string member.

```cs
[StringEncoding(StringEncodingType.SHIFT_JIS)]
[NullTerminated]
public string JapaneseTitle { get; set; } = "";
```

#### Sequences

*Note: "Sequence" is the term used within Schema to refer to arrays and lists.*

##### SequenceLength / RSequenceLength / WLengthOfSequence

Specifies how an array or list's element count is obtained:

1. **Constant length** (`[SequenceLength(4)]`): fixed number of elements (unless the sequence is already fixed-length/readonly).
2. **Preceding count integer** (`[SequenceLength(SchemaIntegerType.UINT32)]`): reads/writes the count immediately before elements.
3. **Another member** (`[RSequenceLength(nameof(ItemCount))]` + optional `[WLengthOfSequence(nameof(Items))]`): reads count from another member and writes that count automatically when serializing.

```cs
[WLengthOfSequence(nameof(Items))]
public uint ItemCount { get; private set; }

[RSequenceLength(nameof(ItemCount))]
public ushort[] Items { get; set; } = [];

[SequenceLength(4)]
public byte[] FourBytes { get; set; } = [];

[SequenceLength(SchemaIntegerType.UINT16)]
public List<float> PrefixedFloats { get; } = [];
```

##### RUntilEof

Reads elements continuously until the current reader/scoped read reaches EOF (`br.Eof`).

```cs
[RUntilEof]
public byte[] TrailingBytes { get; set; } = [];
```

##### PointersToElements / PointersToElementsOrNull / RPointersToElements / RPointersToElementsOrNull

Serializes a contiguous pointer table directly over `T[]` or `List<T>` elements (containers including `IChildOf<T>`/`IIndexed`, primitives, known structs, or strings) without wrapper objects:

- **On `Read`:** reads `N` pointers (according to the sequence length) and deserializes each non-null element with `br.ScopedReadAt(ptr, ...)`. With `[PointersToElementsOrNull]` / `[RPointersToElementsOrNull]` (default `nullValue = 0`), matching pointers yield `null`.
- **On `Write`:** `[PointersToElements]` / `[PointersToElementsOrNull]` emits `N` delayed pointer placeholders and writes the element payloads either inline after the table or deferred into a `[WAddToSection]` block (`[RPointersToElements]` / `[RPointersToElementsOrNull]` skips writing the pointer table itself).
- **Relative bases:** Supports optional `Base = ...`, `BaseSection = "..."` (write-side section start origin), and `SelfRelative = true` (relative to each pointer slot's own position).

```cs
[BinarySchema]
[WEmitSectionAtEnd("Strings")]
public partial class StringTable : IBinaryConvertible {
  [SequenceLength(SchemaIntegerType.UINT32)]
  [PointersToElementsOrNull(SchemaIntegerType.UINT32)]
  [NullTerminated]
  [WAddToSection("Strings")]
  public string?[] Names { get; set; } = [];
}
```

#### Pointers, Memory Layout, Scoped Reads, & Sections

##### WPointerTo / WPointerToOrNull

Marks an integer field/property as a delayed write-time pointer holding the offset of another member (by default relative to stream start or enclosing `[LocalPositions]`). `[WPointerToOrNull(nameof(Member), nullValue: 0)]` writes `nullValue` when the target member is `null`.

Optional relative-base modes (mutually exclusive):
- `Base = nameof(Member)` (or a member path such as `nameof(Parent.DataStart)`): writes `targetPos - basePos`.
- `BaseSection = "Data"`: writes `targetPos - sectionStartPos` (where `"Data"` is emitted via `[WEmitSectionAtEnd("Data")]` in scope).
- `SelfRelative = true`: writes `targetPos - pointerFieldPos`.

##### RAtPosition / RAtPositionOrNull

Jumps temporarily (`var tmp = br.Position; ... br.Position = tmp;`) to read a member at a given member offset (`[RAtPosition(nameof(DataOffset))]`) or fixed constant offset (`[RAtPosition(0x20)]`) during `Read`, without affecting `Write`. `[RAtPositionOrNull(nameof(DataOffset), nullValue: 0)]` checks the raw offset against `nullValue` and assigns `null` instead of seeking when matched.

Optional relative-base modes (mutually exclusive):
- `Base = nameof(DataStart)` (or a path through `[Provide]`/`[Inject]`, e.g., `nameof(offsets_) + "." + nameof(IWorldOffsets.MainDataOffset)` paired with `[RPosition]`): seeks to `baseOffset + rawOffset`.
- `SelfRelative = true`: seeks relative to the offset field's own read position (`offsetFieldPos + rawOffset`), or relative to the current read position for constant offsets.

```cs
[BinarySchema]
public partial class OffsetPacket : IBinaryConvertible {
  [WPointerToOrNull(nameof(Label), nullValue: 0)]
  public uint LabelOffset { get; private set; }

  [RAtPosition(0x10)]
  public uint FixedHeaderValue { get; set; }

  [RAtPositionOrNull(nameof(LabelOffset), nullValue: 0)]
  [NullTerminated]
  public string? Label { get; set; }
}
```

##### Shared

Marks an out-of-line reference member (`[RAtPosition]`, `[RAtPositionOrNull]`, `[WAddToSection]`) or pointer-table sequence (`[PointersToElements*]`, `[RPointersToElements*]`) holding class containers or strings so shared references are deduplicated by physical stream address on `Read` and by reference identity on `Write`:

- **On `Read`:** looks up `(br.GetAbsolutePosition(), typeof(T))` in `ReadContext`; hits reuse the existing instance instead of allocating and reading again (safe across `[LocalPositions]` boundaries).
- **On `Write`:** tracks written object references by reference equality in `WriteContext`; repeated references emit their payload once and alias all `[WPointerTo*]` / `[PointersToElements*]` offsets to the first instance's position.

##### WAddToSection / WEmitSectionAtEnd

Defers write-time serialization of out-of-line members (or `[PointersToElements]` payloads) into named section queues managed by `IBinaryWriter`'s write context, flushed at the end of `Write` in explicit `[WEmitSectionAtEnd]` order (inside `[LocalPositions]` and container `[Endianness]`, before `[AlignEnd]`), preserving `MarkStartOfMember` and endianness precedence.

- Child/element/`[UnionCase]` containers can use `[WAddToSection]` to feed an enclosing parent's `[WEmitSectionAtEnd]` within the same local space.
- Both compile-time graph validation and a runtime check in `CompleteAndCopyTo` enforce that every `[WAddToSection]` has a matching `[WEmitSectionAtEnd]` before reaching a root or local-space boundary (`[LocalPositions]` / manual `PushLocalSpace()`).

```cs
[BinarySchema]
[LocalPositions]
[WEmitSectionAtEnd("Data")]
[WEmitSectionAtEnd("Strings")]
public partial class SectionedArchive : IBinaryConvertible {
  [WPointerTo(nameof(Name))]
  public uint NameOffset { get; private set; }

  [WPointerTo(nameof(Payload))]
  public uint PayloadOffset { get; private set; }

  [RAtPosition(nameof(NameOffset))]
  [NullTerminated]
  [WAddToSection("Strings")]
  public string Name { get; set; } = "";

  [RAtPosition(nameof(PayloadOffset))]
  [WAddToSection("Data")]
  public byte[] Payload { get; set; } = [];
}
```

##### ScopedSize / RScopedSize

Clamps `IBinaryReader` reads to a scoped read window (`br.ScopedRead(...)`, advancing cleanly past any unread trailing bytes and bounding `[RUntilEof]`), and on `Write` automatically measures `IMMEDIATE_VALUE` blocks via `bw.ScopedWrite(...)`:

- `[ScopedSize(SchemaIntegerType.UINT32, sizeOffset: 0)]`: reads/writes an immediate size prefix around the member payload (`sizeOffset` adjusts stored header sizes, e.g., `sizeOffset: -8` when the stored size includes an 8-byte header).
- `[ScopedSize(16)]`: reads a fixed-size `16`-byte scoped read window.
- `[RScopedSize(nameof(PayloadSize), sizeOffset: 0)]`: uses another member's value on read (commonly paired with `[WSizeOfMember]`).

```cs
[BinarySchema]
public partial class SizedChunk : IBinaryConvertible {
  [WSizeOfMember(nameof(ExplicitBody))]
  public uint ExplicitSize { get; private set; }

  [RScopedSize(nameof(ExplicitSize))]
  public Payload ExplicitBody { get; } = new();

  [ScopedSize(SchemaIntegerType.UINT32)]
  public Payload ImmediateBody { get; } = new();
}
```

##### LocalPositions

Applies `[LocalPositions]` to a class or struct so `PushLocalSpace()` / `PopLocalSpace()` wraps all member reads/writes, making offsets and `[WPointerTo]` pointers relative to the start of that container rather than the start of the entire stream.

##### RPosition

Reads (`long` setter) or asserts (`long` getter-only) the current `br.Position` without consuming stream bytes.

##### WSizeOfMember / WSizeOfStream

Populates an integer member automatically at write time using delayed writes:

- `[WSizeOfMember(nameof(Member))]`: writes the serialized byte size of `Member` (also works with `[RScopedSize]`).
- `[WSizeOfStream]`: writes the total serialized byte length of the enclosing stream.
