using CircuitEditor.Core.Code;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CircuitEditor.App.Interaction;

internal sealed partial class EditorCompletionFilter : ObservableObject
{
    internal static IReadOnlyList<EditorCompletionFilterOption> Options { get; } =
    [
        new("Все", null), new("Функции", ApiEntryKind.Function), new("Методы", ApiEntryKind.Method),
        new("Константы", ApiEntryKind.Constant), new("Типы", ApiEntryKind.Type),
        new("Регистры", ApiEntryKind.Register), new("Сниппеты", ApiEntryKind.Snippet)
    ];
    public IReadOnlyList<EditorCompletionFilterOption> Filters => Options;
    [ObservableProperty] private EditorCompletionFilterOption selected = Options[0];
    [ObservableProperty] private EditorApiCard? documentation;
}
