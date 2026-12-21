namespace schema.text.writer;

public interface IIndentable {
  int CurrentIndentAmount { get; }
  void EnterBlockAndIndent();
  void ExitBlockAndOutdent();
}

