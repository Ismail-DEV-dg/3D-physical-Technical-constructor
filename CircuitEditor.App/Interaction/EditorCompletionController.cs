using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Code;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.CodeCompletion;

namespace CircuitEditor.App.Interaction;

internal sealed class EditorCompletionController : IDisposable
{
    private readonly TextEditor editor;
    private readonly CodeViewModel model;
    private CompletionWindow? popup;
    private EditorCompletionFilter? filters;
    private bool manual;
    private int? pendingOffset;
    internal CompletionWindow? Popup => popup;

    internal EditorCompletionController(TextEditor editor, CodeViewModel model)
    {
        this.editor = editor;
        this.model = model;
        editor.TextArea.TextEntered += Entered;
        editor.TextArea.TextEntering += Entering;
        editor.TextArea.Caret.PositionChanged += CaretChanged;
    }

    private void Entering(object? sender, TextCompositionEventArgs e)
    {
        if (!e.Handled && popup?.CompletionList.SelectedItem is EditorCompletionData item &&
            item.Kind != ApiEntryKind.Snippet && e.Text is "(" or ";" or "." or " ")
            popup.CompletionList.RequestInsertion(e);
    }

    private void Entered(object? sender, TextCompositionEventArgs e)
    {
        if (popup is not null || !model.AutomaticCompletion || e.Text.Length != 1)
            return;
        var value = e.Text[0];
        if (char.IsAsciiLetterOrDigit(value) || value is '_' or '.' or '>' or ':' or '#' or '<' or '"')
            Open(false);
    }

    private void CaretChanged(object? sender, EventArgs e)
    {
        if (popup is not null)
            Refresh();
    }

    internal void Open(bool explicitRequest)
    {
        if (popup is not null)
        {
            if (explicitRequest)
            {
                manual = true;
                Refresh();
            }
            return;
        }
        var text = editor.Text;
        var offset = editor.CaretOffset;
        var query = ApiCompletionContext.At(text, offset);
        if (!explicitRequest && query is { Directive: false, Includes: false, Receiver: null } &&
            query.Prefix.Length < 2)
            return;
        if (!query.Includes && !EditorTypingController.IsCode(text, query.Start))
            return;
        if (model.Intelligence is { IsReady: false })
        {
            pendingOffset = offset;
            manual = explicitRequest;
            return;
        }
        manual = explicitRequest;
        var items = Suggestions(text, offset, query);
        if (items.Length == 0)
            return;

        popup = new CompletionWindow(editor.TextArea)
        {
            StartOffset = query.Start, WindowStyle = WindowStyle.None, AllowsTransparency = true,
            ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, MaxHeight = 315,
            Template = (ControlTemplate)editor.FindResource("CodeCompletionWindowTemplate")
        };
        popup.CompletionList.IsFiltering = false;
        popup.Resources["MonoFont"] = editor.FontFamily;
        popup.DataContext = filters = new EditorCompletionFilter();
        filters.PropertyChanged += FilterChanged;
        popup.CompletionList.SelectionChanged += SelectionChanged;
        popup.Closed += Closed;
        popup.Show();
        popup.CompletionList.ApplyTemplate();
        popup.CompletionList.ListBox.ItemTemplate = (DataTemplate)editor.FindResource("CodeCompletionRow");
        popup.CompletionList.ListBox.Style = (Style)editor.FindResource(typeof(ListBox));
        popup.CompletionList.ListBox.ItemContainerStyle = (Style)editor.FindResource("CodeCompletionListItem");
        UpdateItems(items, query);
    }

    private void Refresh()
    {
        if (popup is null)
            return;
        var text = editor.Text;
        var offset = editor.CaretOffset;
        var query = ApiCompletionContext.At(text, offset);
        if (query.Start != popup.StartOffset)
        {
            Dismiss();
            return;
        }
        UpdateItems(Suggestions(text, offset, query), query);
    }

    private ApiSuggestion[] Suggestions(string text, int offset, ApiQuery query)
    {
        var entries = model.Intelligence?.GetSuggestions(text, offset, model.Board, query, manual, filters?.Selected.Kind) ?? [];
        if (query is { Includes: false, Directive: false, Receiver: null } && filters?.Selected.Kind is null)
        {
            var fallback = model.Completions.Where(item =>
                item.Text.StartsWith(query.Prefix, StringComparison.OrdinalIgnoreCase) &&
                entries.All(entry => !entry.Entry.Name.Equals(item.Text, StringComparison.Ordinal)) &&
                (model.Intelligence is null || model.Board == BoardKind.Esp32 || item.Category is "Project" or "Pin"));
            return entries.Concat(fallback.Select(item => new ApiSuggestion(
                new("legacy:" + item.Text, item.Text, ApiEntryKind.Constant, [model.Board], Description: item.Description),
                null, true, null, 0))).Take(100).ToArray();
        }
        return entries.ToArray();
    }

    private void UpdateItems(ApiSuggestion[] items, ApiQuery query)
    {
        if (popup is null)
            return;
        var list = popup.CompletionList;
        var name = list.SelectedItem?.Text;
        list.CompletionData.Clear();
        foreach (var item in items)
            list.CompletionData.Add(new EditorCompletionData(item, query, model));
        // Let AvalonEdit refresh its ItemsSource after a custom rank/filter update.
        list.SelectItem("");
        list.SelectedItem = list.CompletionData.FirstOrDefault(item => item.Text == name)
            ?? list.CompletionData.FirstOrDefault();
    }

    private void FilterChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorCompletionFilter.Selected))
            Refresh();
    }

    private void SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (filters is not null)
            filters.Documentation = (popup?.CompletionList.SelectedItem as EditorCompletionData)?.Card;
    }

    private void Closed(object? sender, EventArgs e)
    {
        if (popup is not null)
        {
            popup.Closed -= Closed;
            popup.CompletionList.SelectionChanged -= SelectionChanged;
        }
        if (filters is not null)
            filters.PropertyChanged -= FilterChanged;
        popup = null;
        filters = null;
    }

    internal void Dismiss() => popup?.Close();
    internal void RetryPending()
    {
        var offset = pendingOffset;
        pendingOffset = null;
        if (offset == editor.CaretOffset)
            Open(manual);
    }
    public void Dispose()
    {
        editor.TextArea.TextEntered -= Entered;
        editor.TextArea.TextEntering -= Entering;
        editor.TextArea.Caret.PositionChanged -= CaretChanged;
        Dismiss();
    }
}
