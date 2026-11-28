using System.Text.RegularExpressions;
using CircuitEditor.Core.Code;
using ICSharpCode.AvalonEdit.Snippets;

namespace CircuitEditor.App.Interaction;

internal static partial class EditorSnippetInsertion
{
    internal static Snippet Create(EditorSnippet template, string indent, string newline, int indentSize)
    {
        var snippet = new Snippet();
        var fields = new Dictionary<int, SnippetReplaceableTextElement>();
        var text = template.Template.Replace("\n", newline + indent, StringComparison.Ordinal)
            .Replace(newline + indent + "  ", newline + indent + new string(' ', indentSize), StringComparison.Ordinal);
        var offset = 0;
        foreach (Match match in Field().Matches(text))
        {
            AddText(text[offset..match.Index]);
            var number = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            if (number == 0)
                snippet.Elements.Add(new SnippetCaretElement());
            else if (fields.TryGetValue(number, out var existing))
                snippet.Elements.Add(new SnippetBoundElement { TargetElement = existing });
            else
            {
                var item = new SnippetReplaceableTextElement { Text = match.Groups[2].Value };
                fields.Add(number, item);
                snippet.Elements.Add(item);
            }
            offset = match.Index + match.Length;
        }
        AddText(text[offset..]);
        return snippet;

        void AddText(string value)
        {
            if (value.Length != 0)
                snippet.Elements.Add(new SnippetTextElement { Text = value });
        }
    }

    [GeneratedRegex("\\$(\\d+)\\{([^}]*)\\}")]
    private static partial Regex Field();
}
