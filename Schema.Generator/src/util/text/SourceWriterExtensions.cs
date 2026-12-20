namespace schema.util.text;

public static class SourceWriterExtensions {
  public static ISourceWriter WriteLine(this ISourceWriter sw, string text)
    => sw.WriteLine(text);

  public static ISourceWriter WriteLine(this ISourceWriter sw)
    => sw.WriteLine();
}