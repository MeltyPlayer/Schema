namespace schema.util.text;

public static class SourceWriterExtensions {
  public static ISourceWriter WriteLine(this ISourceWriter sw, string text)
    => sw.Write($"{text}\n");

  public static ISourceWriter WriteLine(this ISourceWriter sw)
    => sw.Write("\n");
}