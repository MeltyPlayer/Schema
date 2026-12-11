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

The `SchemaBinaryReader` and `SchemaBinaryWriter` classes provide many helpful methods for reading/writing a number of different primitive formats, including basic ones such as `byte`/`int`/`float`, as well as specialized formats such as `Half` (two-byte float), `Int24`/`UInt24`, fixed-point numbers, and `Un8`/`Sn8`/`Un16`/`Sn16` normalized floats (including bulk `ReadHalves` / `WriteHalves` and `ReadNullTerminatedString` / `WriteNullTerminatedString`).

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

Skips a fixed number of bytes before (`[PadStart]`) or after (`[PadEnd]`) a field/property—or at the end of a container with `[PadEnd]` (`br.Position += count;` on read, `bw.WriteZeros(count);` on write)—without declaring a dummy backing field. Padded byte counts are included in `SCHEMA_SIZE` and offset remarks.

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

##### If / RIf

Marks that a nullable field or property is only read/written when a condition is true:

1. **Immediate boolean flag** (`[If(SchemaIntegerType)]`): reads/writes a boolean integer immediately before the member (`this.Value != null` on write).
2. **Another boolean member** (`[RIf(nameof(HasValue))]`): reads the member when `HasValue` is true (clears to `null` otherwise), and writes it when non-null.

```cs
[IntegerFormat(SchemaIntegerType.Byte)]
public bool HasValue { get; set; }

[RIf(nameof(this.HasValue))]
public int? ConditionalFromMember { get; set; }

[If(SchemaIntegerType.UInt32)]
public ushort? ConditionalWithImmediateFlag { get; set; }
```

#### Discriminated Unions

##### SwitchOn / SwitchCase

Reads and writes polymorphic interface/base-class members based on a tag field or property (`tagMemberName`, including dotted sub-paths such as `nameof(Header) + "." + nameof(Header.Kind)`).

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

#### Numbers & Enums

##### IntegerFormat

Specifies the integer representation (`SchemaIntegerType`) used when serializing `bool`, `enum`, or converted integer values.

```cs
[IntegerFormat(SchemaIntegerType.Byte)]
public bool Flag { get; set; }

[IntegerFormat(SchemaIntegerType.UInt16)]
public MyEnum EnumValue { get; set; }
```

##### NumberFormat

Specifies a generalized binary number format (`SchemaNumberType`, such as normalized integers `UNorm8`/`SNorm8`/`UNorm16`/`SNorm16`, 16-bit `Half`, or 24-bit `Int24`/`UInt24`) for a numeric field or property.

```cs
[NumberFormat(SchemaNumberType.UNorm16)]
public float NormalizedWeight { get; set; }

[NumberFormat(SchemaNumberType.Half)]
public float HalfPrecisionValue { get; set; }
```

##### FixedPoint

Reads/writes signed or unsigned fixed-point numbers (`(signBits, integerBits, fractionBits)`) into `float` or `double` members.

```cs
[FixedPoint(1, 3, 12)]
public float FixedValue { get; set; }
```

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

Configures the character encoding (`StringEncodingType`: `Ascii`, `Utf8`, `Utf16`, `Utf32`, `ShiftJis`) for a string member.

```cs
[StringEncoding(StringEncodingType.ShiftJis)]
[NullTerminated]
public string JapaneseTitle { get; set; } = "";
```

#### Elements & Sequences

*Note: Arrays, `List<T>`, `ImmutableArray<T>`, and custom collections implementing `IElements<,>`, `IConstLengthElements<,>`, or `IReadOnlyElements<,>` are all supported.*

##### ElementCount / RElementCount / WElementCountOf

Specifies how an array or list's element count is obtained:

1. **Constant count** (`[ElementCount(4)]`): fixed number of elements (unless the collection is already fixed-length/readonly).
2. **Preceding count integer** (`[ElementCount(SchemaIntegerType.UInt32)]`): reads/writes the count immediately before elements.
3. **Another member** (`[RElementCount(nameof(ItemCount))]` + optional `[WElementCountOf(nameof(Items))]`): reads count from another member and writes that count automatically when serializing.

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

##### WDeferWithin / WEmitDeferredAtEnd

Defers write-time serialization of out-of-line members (or `[PointersToElements]` payloads) into named queues managed by `IBinaryWriter`'s write context, flushed at the end of `Write` in explicit `[WEmitDeferredAtEnd]` order (inside `[PositionOrigin]` and container `[Endianness]`, before `[AlignEnd]`), preserving `MarkStartOfMember` and endianness precedence.

- Child/element/`[SwitchCase]` containers can use `[WDeferWithin]` to feed an enclosing parent's `[WEmitDeferredAtEnd]` within the same position origin.
- Both compile-time graph validation and a runtime check in `CompleteAndCopyTo` enforce that every `[WDeferWithin]` has a matching `[WEmitDeferredAtEnd]` before reaching a root or position origin boundary (`[PositionOrigin]` / manual `PushPositionScope()`).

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

- `[ScopedSize(SchemaIntegerType.UInt32, sizeOffset: 0)]`: reads/writes an immediate size prefix around the member payload (`sizeOffset` adjusts stored header sizes, e.g., `sizeOffset: -8` when the stored size includes an 8-byte header).
- `[ScopedSize(16)]`: reads a fixed-size `16`-byte scoped read window.
- `[RScopedSize(nameof(PayloadSize), sizeOffset: 0)]`: uses another member's value on read (commonly paired with `[WSizeOfMember]`).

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
