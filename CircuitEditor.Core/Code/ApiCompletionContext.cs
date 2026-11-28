namespace CircuitEditor.Core.Code;

/// <summary>Extracts an editor query without treating arbitrary comments or literals as C++ code.</summary>
public static class ApiCompletionContext
{
    /// <summary>Returns the current completion segment and its syntactic context.</summary>
    public static ApiQuery At(string text, int offset)
    {
        var lineStart = offset;
        while (lineStart > 0 && text[lineStart - 1] != '\n')
            lineStart--;
        var line = text.AsSpan(lineStart, offset - lineStart).TrimStart();
        if (line.StartsWith("#", StringComparison.Ordinal))
        {
            var directive = line[1..].TrimStart();
            if (directive.StartsWith("include", StringComparison.Ordinal))
            {
                var argument = directive[7..].TrimStart();
                if (argument.Length != 0 && argument[0] is '<' or '"' && argument[1..].IndexOfAny('>', '"') < 0)
                {
                    var prefix = argument[1..].ToString();
                    return new(offset - prefix.Length, prefix, Includes: true);
                }
            }
            if (directive.IsEmpty || directive.ToString().All(IsIdentifierChar))
                return new(offset - directive.Length, directive.ToString(), Directive: true);
        }
        var start = offset;
        while (start > 0 && IsIdentifierChar(text[start - 1]))
            start--;
        var receiverEnd = start;
        while (receiverEnd > 0 && char.IsWhiteSpace(text[receiverEnd - 1]))
            receiverEnd--;
        var punctuation = text.AsSpan(0, receiverEnd);
        var operatorLength = punctuation.EndsWith("->", StringComparison.Ordinal)
            || punctuation.EndsWith("::", StringComparison.Ordinal) ? 2
            : punctuation.EndsWith(".", StringComparison.Ordinal) ? 1 : 0;
        var receiver = operatorLength == 0 ? null : Receiver(text, receiverEnd - operatorLength);
        return new(start, text[start..offset], receiver);
    }

    internal static bool IsIdentifierChar(char value) => value == '_' || char.IsAsciiLetterOrDigit(value);

    private static string Receiver(string text, int end)
    {
        while (end > 0 && char.IsWhiteSpace(text[end - 1]))
            end--;
        var start = end;
        while (start > 0 && IsIdentifierChar(text[start - 1]))
            start--;
        return text[start..end];
    }
}
