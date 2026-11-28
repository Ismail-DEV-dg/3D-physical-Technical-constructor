using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Code;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.CodeCompletion;

namespace CircuitEditor.App.Interaction;

internal sealed class EditorIntelligenceHints : IDisposable
{
    private readonly TextEditor editor;
    private readonly CodeViewModel model;
    private readonly EditorCompletionController completion;
    private ToolTip? quickInfo;
    private OverloadInsightWindow? signatures;
    private EditorSignatureProvider? provider;
    private int callOffset = -1;

    internal EditorIntelligenceHints(TextEditor editor, CodeViewModel model, EditorCompletionController completion)
    {
        this.editor = editor;
        this.model = model;
        this.completion = completion;
        editor.TextArea.TextView.MouseHover += Hover;
        editor.TextArea.TextView.MouseHoverStopped += HoverStopped;
        editor.TextArea.Caret.PositionChanged += CaretChanged;
    }

    private void Hover(object sender, MouseEventArgs e)
    {
        if (completion.Popup is not null || signatures is not null || model.Intelligence is not { IsReady: true } intelligence)
            return;
        if (editor.GetPositionFromPoint(e.GetPosition(editor)) is not { } position)
            return;
        var line = editor.Document.GetLineByNumber(position.Line);
        if (position.Column > line.Length)
            return;
        var offset = line.Offset + position.Column - 1;
        var text = editor.Text;
        if (!(char.IsAsciiLetterOrDigit(text[offset]) || text[offset] == '_') ||
            !EditorTypingController.IsCode(text, offset))
            return;
        if (intelligence.QuickInfo(text, offset, model.Board) is not { } suggestion)
            return;
        quickInfo = new ToolTip
        {
            Content = new EditorApiCard(suggestion), PlacementTarget = editor, MaxWidth = 350,
            ContentTemplate = (DataTemplate)editor.FindResource("CodeApiCard")
        };
        quickInfo.Resources["MonoFont"] = editor.FontFamily;
        quickInfo.SetResourceReference(Control.BackgroundProperty, "PanelBrush");
        quickInfo.SetResourceReference(Control.BorderBrushProperty, "LineBrush");
        quickInfo.IsOpen = true;
    }

    private void HoverStopped(object sender, MouseEventArgs e) => DismissQuickInfo();

    private void CaretChanged(object? sender, EventArgs e)
    {
        DismissQuickInfo();
        var offset = editor.CaretOffset;
        var trigger = offset > 0 && editor.Document.GetCharAt(offset - 1) is '(' or ',';
        if (signatures is not null || trigger)
            ShowSignatureHelp();
    }

    internal void ShowSignatureHelp()
    {
        var text = editor.Text;
        var offset = editor.CaretOffset;
        if (model.Intelligence is not { IsReady: true } || completion.Popup is not null ||
            ApiCallContext.At(text, offset) is not { } context || !EditorTypingController.IsCode(text, offset))
        {
            signatures?.Close();
            return;
        }
        if (signatures is not null && callOffset == context.ParenthesisOffset)
        {
            provider!.UpdateArgument(context.ArgumentIndex);
            return;
        }
        signatures?.Close();
        var candidate = model.Intelligence.QuickInfo(text, context.NameOffset, model.Board);
        if (candidate is not { Available: true, Entry.Overloads.Count: > 0 })
            return;
        provider = new EditorSignatureProvider(candidate.Entry, candidate.Entry.Overloads, context.ArgumentIndex);
        callOffset = context.ParenthesisOffset;
        signatures = new OverloadInsightWindow(editor.TextArea)
        {
            Provider = provider, StartOffset = callOffset + 1,
            FontFamily = editor.FontFamily, MaxWidth = 510
        };
        signatures.SetResourceReference(Control.BackgroundProperty, "PanelBrush");
        signatures.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        signatures.Closed += SignatureClosed;
        signatures.Show();
    }

    private void SignatureClosed(object? sender, EventArgs e)
    {
        if (signatures is not null)
            signatures.Closed -= SignatureClosed;
        signatures = null;
        provider = null;
        callOffset = -1;
    }

    private void DismissQuickInfo()
    {
        if (quickInfo is not null)
            quickInfo.IsOpen = false;
        quickInfo = null;
    }

    public void Dispose()
    {
        editor.TextArea.TextView.MouseHover -= Hover;
        editor.TextArea.TextView.MouseHoverStopped -= HoverStopped;
        editor.TextArea.Caret.PositionChanged -= CaretChanged;
        DismissQuickInfo();
        signatures?.Close();
    }
}
