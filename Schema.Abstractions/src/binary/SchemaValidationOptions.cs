#if !NET5_0_OR_GREATER
namespace System.Runtime.CompilerServices {
  internal static class IsExternalInit { }
}
#endif

namespace schema.binary {
  public sealed class SchemaValidationOptions {
    public static SchemaValidationOptions Default { get; } = new();
    public static SchemaValidationOptions Strict { get; } = new() {
        ValidatePadding = true,
    };

    public bool ValidatePadding { get; init; }
  }
}

