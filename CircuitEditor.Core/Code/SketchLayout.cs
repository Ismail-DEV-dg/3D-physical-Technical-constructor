using System.Text;

namespace CircuitEditor.Core.Code;

/// <summary>Indentation and delimiter analysis shared by the sketch editor's commands.</summary>
public static class SketchLayout
{
    /// <summary>Adjusts leading indentation while preserving multiline literals and continued macros.</summary>
    public static string Format(string text, int indentSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(indentSize);
        var byLine = CppTokenScanner.Scan(text, includeLiterals: true).ToLookup(token => token.Line);
        var lines = text.Split('\n');
        var output = new StringBuilder(text.Length);
        var depth = 0;
        var protectedUntil = 0;
        var continuedMacro = false;
        var inBlockComment = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var trimmed = line.TrimStart(' ', '\t');
            var tokens = byLine[i + 1].ToArray();
            var directive = trimmed.StartsWith('#');
            var preserve = continuedMacro || inBlockComment || i < protectedUntil;
            foreach (var token in tokens)
            {
                if (token.Text.Contains('\n'))
                    protectedUntil = Math.Max(protectedUntil, i + token.Text.Count(value => value == '\n') + 1);
            }
            inBlockComment = UpdateBlockState(inBlockComment, line, tokens, i < protectedUntil);
            if (preserve)
                output.Append(line);
            else if (!string.IsNullOrWhiteSpace(trimmed))
            {
                var closing = tokens.TakeWhile(token => token.Text == "}").Count();
                output.Append(' ', directive ? 0 : Math.Max(0, depth - closing) * indentSize).Append(trimmed);
                if (!directive)
                    depth = Math.Max(0, depth + tokens.Count(token => token.Text == "{") - tokens.Count(token => token.Text == "}"));
            }
            else if (line.EndsWith('\r'))
                output.Append('\r');
            if (i + 1 < lines.Length)
                output.Append('\n');
            continuedMacro = (directive || continuedMacro) && trimmed.TrimEnd('\r').EndsWith('\\');
        }
        return output.ToString();
    }

    private static bool UpdateBlockState(bool state, string line, CppToken[] tokens, bool inLiteral)
    {
        if (inLiteral)
            return state;
        var slices = tokens.Where(item => item.Text.Contains('"') || item.Text.StartsWith('\''))
            .Select(item => (Start: item.Column - 1, End: item.Column - 1 + item.Text.Length)).ToArray();
        for (var i = 0; i < line.Length - 1; i++)
        {
            if (slices.Any(slice => i >= slice.Start && i < slice.End))
                continue;
            if (state && line[i] == '*' && line[i + 1] == '/')
            {
                state = false;
                i++;
            }
            else if (!state && line[i] == '/')
            {
                if (line[i + 1] == '/')
                    break;
                if (line[i + 1] == '*')
                {
                    state = true;
                    i++;
                }
            }
        }
        return state;
    }

    /// <summary>Returns matching delimiter offsets around a caret, ignoring comments and literals.</summary>
    public static (int Left, int Right)? BracketPair(string text, int offset)
    {
        if (text.Length == 0 || offset == 0 && !IsBracket(text[0]))
            return null;
        var target = offset > 0 && IsBracket(text[offset - 1]) ? offset - 1 : offset;
        if (target >= text.Length || !IsBracket(text[target]))
            return null;

        var stack = new Stack<CppToken>();
        foreach (var token in CppTokenScanner.Scan(text))
        {
            if (token.Text is "(" or "[" or "{")
                stack.Push(token);
            else if (token.Text is ")" or "]" or "}")
            {
                if (!stack.TryPop(out var opening) || !Matches(opening.Text, token.Text))
                {
                    stack.Clear();
                    continue;
                }
                if (target == opening.Offset || target == token.Offset)
                    return (opening.Offset, token.Offset);
            }
        }
        return null;
    }

    internal static bool Matches(string open, string close) =>
        (open, close) is ("(", ")") or ("[", "]") or ("{", "}");

    private static bool IsBracket(char value) => value is '(' or ')' or '[' or ']' or '{' or '}';
}
