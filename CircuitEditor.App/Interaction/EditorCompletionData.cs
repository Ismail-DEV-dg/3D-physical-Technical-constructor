using System.Windows.Media;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Code;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;

namespace CircuitEditor.App.Interaction;

internal sealed class EditorCompletionData(ApiSuggestion suggestion, ApiQuery query, CodeViewModel model) : ICompletionData
{
    public ImageSource? Image => null;
    public string Text => suggestion.Entry.Name;
    public object Content => this;
    public object? Description => null; // The shared card is displayed alongside the list.
    public double Priority => suggestion.Rank;
    public ApiEntryKind Kind => suggestion.Entry.Kind;
    public EditorApiCard Card { get; } = new(suggestion);
    public string Badge => Kind switch
    {
        ApiEntryKind.Function or ApiEntryKind.Method => "ƒ",
        ApiEntryKind.Class or ApiEntryKind.Type => "T",
        ApiEntryKind.Register => "R",
        ApiEntryKind.Macro or ApiEntryKind.Directive => "#",
        ApiEntryKind.Header => "H",
        ApiEntryKind.Snippet => "{}",
        _ => "·"
    };
    public string State => !suggestion.Available ? "Другая плата" :
        suggestion.MissingHeader is not null ? "+ include" :
        suggestion.Entry.Deprecated ? "Устарело" : suggestion.Entry.Library ?? "";

    public void Complete(TextArea textArea, ISegment segment, EventArgs insertionRequestEventArgs)
    {
        if (!suggestion.Available)
            return;
        var document = textArea.Document;
        var newline = document.Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var import = suggestion.MissingHeader is { } header ? $"#include <{header}>{newline}" : "";
        var replacement = Text;
        if (query.Includes)
        {
            var end = document.GetCharAt(query.Start - 1) == '"' ? '"' : '>';
            if (segment.EndOffset == document.TextLength || document.GetCharAt(segment.EndOffset) != end)
                replacement += end;
        }
        if (query.Directive && Kind == ApiEntryKind.Directive)
            replacement += query.Prefix == "include" ? "" : " ";
        var template = Kind == ApiEntryKind.Snippet ? EditorSnippets.All.FirstOrDefault(item => item.Name == Text) : null;
        var length = template?.Template.Length ?? replacement.Length;
        if ((long)document.TextLength - segment.Length + length + import.Length > SketchDocument.MaximumTextLength)
        {
            model.Output.Append("Текст превышает допустимый размер скетча.");
            return;
        }
        using var update = document.RunUpdate();
        var start = document.CreateAnchor(segment.Offset);
        start.SurviveDeletion = true;
        start.MovementType = AnchorMovementType.AfterInsertion;
        if (template is null)
        {
            document.Replace(segment, replacement);
            if (import.Length != 0)
                document.Insert(0, import);
            return;
        }
        var line = document.GetLineByOffset(segment.Offset);
        var indent = new string(document.GetText(line.Offset, segment.Offset - line.Offset).TakeWhile(char.IsWhiteSpace).ToArray());
        document.Remove(segment.Offset, segment.Length);
        textArea.Caret.Offset = start.Offset;
        textArea.ClearSelection();
        EditorSnippetInsertion.Create(template, indent, newline, textArea.Options.IndentationSize).Insert(textArea);
    }
}
