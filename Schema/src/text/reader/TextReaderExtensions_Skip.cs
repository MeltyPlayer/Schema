namespace schema.text.reader;

public static partial class TextReaderExtensions {
  public static void SkipWhitespace(this ITextReader tr)
    => tr.SkipManyIfPresent(TextReaderConstants.WHITESPACE_CHARS);

  public static void SkipToEndOfLine(this ITextReader tr) {
    if (tr.Eof) {
      return;
    }

    tr.SkipUpToStartOfTerminator(TextReaderConstants.NEWLINE_CHARS);
    if (!tr.Matches('\n') && tr.Matches('\r')) {
      tr.SkipOnceIfPresent('\n');
    }
  }

  public static void SkipCommentsAndWhitespace(
      this ITextReader tr,
      string lineCommentPrefix = "//") {
    TryAgain:

    tr.SkipWhitespace();

    if (!string.IsNullOrEmpty(lineCommentPrefix) &&
        tr.Matches(lineCommentPrefix)) {
      tr.SkipToEndOfLine();
      goto TryAgain;
    }

    if (tr.Matches("/*")) {
      tr.SkipUpToAndPastTerminator("*/");
      goto TryAgain;
    }
  }
}