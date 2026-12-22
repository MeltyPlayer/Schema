using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class BitFieldValidator : IContainerValidator {
  public static readonly Rule BITFIELD_REQUIRES_PARTIAL_STRUCT_RULE
      = new(
          "[BitFieldSchema] requires a partial struct",
          "Type '{0}' uses [BitFieldSchema] and must be declared as a partial struct.");

  public static readonly Rule BITFIELD_BACKING_TYPE_INVALID_RULE
      = new(
          "[BitFieldSchema] backing type must be fixed-size unsigned integer",
          "Type '{0}' uses invalid [BitFieldSchema] backing type '{1}'. Allowed types are Byte, UInt16, UInt24, UInt32, and UInt64.");

  public static readonly Rule BITFIELD_PROPERTY_MUST_HAVE_BITS_ATTRIBUTE_RULE
      = new(
          "[BitFieldSchema] property requires [Bits] or [Ignore]",
          "Property '{0}' in [BitFieldSchema] struct '{1}' must have [Bits(...)] or [Ignore].");

  public static readonly Rule BITFIELD_MEMBER_MUST_BE_PARTIAL_PROPERTY_RULE
      = new(
          "[Bits] member must be a partial property",
          "Member '{0}' in [BitFieldSchema] struct '{1}' must be a partial property with at least a getter.");

  public static readonly Rule BITFIELD_UNSUPPORTED_MEMBER_TYPE_RULE
      = new(
          "Unsupported [BitFieldSchema] property type",
          "Property '{0}' has type '{1}', which is not supported in a [BitFieldSchema] struct (use bool, integer, enum, float, double, or Half).");

  public static readonly Rule BITFIELD_BOOL_MUST_BE_ONE_BIT_RULE
      = new(
          "Bool property in [BitFieldSchema] must have bit count 1",
          "Bool property '{0}' specifies {1} bits; bool properties must use [Bits(1)] or [Bits(offset, 1)].");

  public static readonly Rule BITFIELD_SIGNED_MUST_BE_AT_LEAST_TWO_BITS_RULE
      = new(
          "Signed integer property in [BitFieldSchema] must have at least 2 bits",
          "Signed property '{0}' specifies {1} bit; signed integers require at least 2 bits in a [BitFieldSchema].");

  public static readonly Rule BITFIELD_SNORM_MUST_BE_AT_LEAST_TWO_BITS_RULE
      = new(
          "Signed normalized float property in [BitFieldSchema] must have at least 2 bits",
          "SNorm property '{0}' specifies {1} bit; signed normalized channels require at least 2 bits in a [BitFieldSchema].");

  public static readonly Rule BITFIELD_FIXED_POINT_REQUIRES_FLOAT_RULE
      = new(
          $"{nameof(FixedPointAttribute)} in [BitFieldSchema] can only be used on float, double, or Half",
          $"Property '{{0}}' is not a float, double, or Half, so it cannot have {nameof(FixedPointAttribute)}.");

  public static readonly Rule BITFIELD_FIXED_POINT_BIT_COUNT_MISMATCH_RULE
      = new(
          "[FixedPoint] bit count does not match [Bits]",
          "Property '{0}' specifies [FixedPoint({1}, {2}, {3})] whose total bit count does not match [Bits] count ({4}).");

  public static readonly Rule BITFIELD_COUNT_OUT_OF_RANGE_RULE
      = new(
          "[Bits] bit count or offset exceeds backing or property width",
          "Property '{0}' specifies an invalid bit offset/count range that exceeds its property width or the [BitFieldSchema] backing integer width.");

  public static readonly Rule BITFIELD_BITS_OVERLAP_RULE
      = new(
          "Overlapping bit ranges in [BitFieldSchema]",
          "Property '{0}' in [BitFieldSchema] struct '{1}' overlaps bits already assigned to another member or [PadBits].");

  public static readonly Rule BITFIELD_PAD_BITS_CANNOT_COMBINE_WITH_EXPLICIT_OFFSET_RULE
      = new(
          "[PadBits] cannot be combined with explicit [Bits(offset, count)]",
          "Property '{0}' specifies both [PadBits] and an explicit bit offset in [Bits(offset, count)].");

  public static readonly Rule BITFIELD_UNUSED_BITS_RULE
      = new(
          "[BitFieldSchema] has unaccounted bits",
          "[BitFieldSchema] struct '{0}' defines {1} bits across its members and [PadBits], which does not match its {2}-bit backing integer. Fill all bits or set AllowUnusedBits = true.");

  public static readonly Rule BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE
      = new(
          "[Bits]/[PadBits] can only be used inside a [BitFieldSchema] struct",
          "Member '{0}' uses [Bits] or [PadBits], which is only valid inside a [BitFieldSchema] partial struct.");

  public static readonly Rule BITFIELD_CANNOT_COMBINE_WITH_BINARY_SCHEMA_RULE
      = new(
          "[BitFieldSchema] cannot be combined with [BinarySchema]",
          "Type '{0}' cannot specify both [BitFieldSchema] and [BinarySchema].");

  public static readonly Rule BITFIELD_CANNOT_BE_READONLY_RULE
      = new(
          "[BitFieldSchema] struct cannot be readonly",
          "Type '{0}' uses [BitFieldSchema] and cannot be declared as readonly because RawValue and Read mutate the struct.");

  public static readonly Rule BITFIELD_REQUIRED_MEMBER_NOT_SUPPORTED_RULE
      = new(
          "[BitFieldSchema] properties cannot use the 'required' modifier",
          "Property '{0}' in [BitFieldSchema] struct '{1}' cannot be marked 'required'.");

  public static readonly Rule BITFIELD_RESERVED_MEMBER_NAME_RULE
      = new(
          "[BitFieldSchema] member uses reserved generated name",
          "Member '{0}' in [BitFieldSchema] struct '{1}' collides with generated member '{0}'.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    foreach (var memberSymbol in containerSymbol.TypedSymbol.GetMembers()) {
      if (memberSymbol is not (IFieldSymbol or IPropertySymbol) ||
          memberSymbol.Name.Contains("<") ||
          memberSymbol.Name.Contains(">")) {
        continue;
      }

      if (memberSymbol.HasAttribute<BitsAttribute>() ||
          memberSymbol.HasAttribute<PadBitsAttribute>()) {
        containerSymbol.Report(memberSymbol, BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE);
      }
    }
  }
}

