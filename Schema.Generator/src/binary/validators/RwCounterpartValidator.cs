namespace schema.binary.validators;

public sealed class RwCounterpartValidator : IValidator {
  public static readonly Rule MISSING_W_COUNTERPART_RULE
      = new(
          "Read attribute missing write counterpart on IBinaryConvertible",
          "Member '{0}' uses [{1}] on IBinaryConvertible container '{2}', but '{3}' has no matching [{4}] counterpart.");

  public static readonly Rule MISSING_R_COUNTERPART_RULE
      = new(
          "Write attribute missing read counterpart on IBinaryConvertible",
          "Member '{0}' uses [{1}] on IBinaryConvertible container '{2}', but '{3}' has no matching [{4}] counterpart.");

  public static readonly Rule
      R_POINTERS_TO_ELEMENTS_NOT_ALLOWED_ON_CONVERTIBLE_RULE
          = new(
              "Read-only PointersToElements used on IBinaryConvertible",
              "Member '{0}' uses [{1}] on IBinaryConvertible container '{2}'. Use [{3}] instead so pointers are both read and written.");
}

