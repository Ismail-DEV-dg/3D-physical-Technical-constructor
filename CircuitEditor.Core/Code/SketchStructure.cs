namespace CircuitEditor.Core.Code;

/// <summary>Reports recoverable syntax problems that can be recognized without compiling the sketch.</summary>
public static class SketchStructure
{
    /// <summary>Combines delimiter and entry point checks with the editor's platform catalog.</summary>
    public static IReadOnlyList<CodeProblem> Check(string text, BoardKind board, IApiIntelligence? intelligence)
    {
        var result = new List<CodeProblem>();
        var tokens = CppTokenScanner.Scan(text, includeLiterals: true);
        var stack = new Stack<CppToken>();
        var directiveLines = tokens.Where(token => token.Text == "#").Select(token => token.Line).ToHashSet();
        foreach (var token in tokens)
        {
            if (directiveLines.Contains(token.Line))
                continue;
            if (token.Text is "(" or "[" or "{")
                stack.Push(token);
            else if (token.Text is ")" or "]" or "}")
            {
                if (!stack.TryPop(out var opening) || !SketchLayout.Matches(opening.Text, token.Text))
                    result.Add(new($"Непарный символ {token.Text}.", token.Line, token.Column, "Warning", "CODE_DELIMITER"));
            }
            else if (token.Text == "/*" || UnterminatedLiteral(token.Text))
                result.Add(new("Незакрытая строка или комментарий.", token.Line, token.Column, "Warning", "CODE_LITERAL"));
        }
        result.AddRange(stack.Select(token =>
            new CodeProblem($"Непарный символ {token.Text}.", token.Line, token.Column, "Warning", "CODE_DELIMITER")));

        if (result.Count == 0 && SketchEntryPoints.Ensure(text) != text)
            result.Add(new("Проверьте, что определены обе функции setup() и loop().", Severity: "Info", Code: "CODE_ENTRY_POINTS"));
        if (intelligence is not null && result.All(problem => problem.Severity == "Info"))
            result.AddRange(intelligence.DiagnoseCalls(text, tokens, board));
        return result;
    }

    private static bool UnterminatedLiteral(string value)
    {
        if (value.Length == 0 || value[0] is not ('\'' or '"'))
            return false;
        if (value.Length < 2 || value[^1] != value[0])
            return true;
        var backslashes = value[..^1].Reverse().TakeWhile(character => character == '\\').Count();
        return (backslashes & 1) == 1;
    }
}
