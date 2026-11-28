namespace CircuitEditor.Core.Code;

/// <summary>The active call and its zero-based parameter position.</summary>
public sealed record ApiCallContext(int NameOffset, int ParenthesisOffset, int ArgumentIndex)
{
    /// <summary>Finds the nearest call which has not yet been closed at the caret.</summary>
    public static ApiCallContext? At(string text, int offset)
    {
        var tokens = CppTokenScanner.Scan(text[..offset]);
        var nested = new Stack<string>();
        var argument = 0;
        for (var index = tokens.Count - 1; index >= 0; index--)
        {
            var token = tokens[index];
            if (token.Text is ")" or "]" or "}")
            {
                nested.Push(token.Text);
                continue;
            }
            if (token.Text == "," && nested.Count == 0)
                argument++;
            if (token.Text is not ("(" or "[" or "{"))
                continue;
            if (nested.Count > 0)
            {
                if (nested.Pop() != (token.Text switch { "(" => ")", "[" => "]", _ => "}" }))
                    return null;
                continue;
            }
            if (token.Text != "(" || index == 0)
                return null;
            var name = tokens[index - 1];
            if (!char.IsAsciiLetter(name.Text[0]) && name.Text[0] != '_')
                return null;
            return new(name.Offset, token.Offset, argument);
        }
        return null;
    }
}
