using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class MagicValidator
    : IContainerValidator, IValueMemberValidator {
  public static readonly Rule MAGIC_REVERSE_BYTES_INVALID_RULE
      = new(
          $"Invalid [{nameof(MagicAttribute)}.{nameof(MagicAttribute.ReverseBytes)}]",
          $"Target '{{0}}' uses [{nameof(MagicAttribute)}](ReverseBytes = true), which requires non-null-terminated single-byte ASCII/Windows1252/Latin1 magic text.");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol)
    => ValidateTarget_(containerSymbol);

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? memberTypeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes)
    => ValidateTarget_(memberSymbol);

  private static void ValidateTarget_(IBetterSymbol symbol) {
    foreach (var magic in symbol.GetAttributes<MagicAttribute>()) {
      if (!magic.ReverseBytes) {
        continue;
      }

      if (magic.NullTerminated || !IsSingleByteReverseCompatible_(magic)) {
        symbol.Report(MAGIC_REVERSE_BYTES_INVALID_RULE);
        break;
      }
    }
  }

  private static bool IsSingleByteReverseCompatible_(MagicAttribute magic) {
    switch (magic.Encoding) {
      case TextEncoding.Ascii:
      case TextEncoding.Latin1:
      case TextEncoding.Windows1252:
        return true;
      case TextEncoding.Utf8:
        foreach (var ch in magic.Value ?? "") {
          if (ch > 0x7F) {
            return false;
          }
        }
        return true;
      default:
        return false;
    }
  }
}

