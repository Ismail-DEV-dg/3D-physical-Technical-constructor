using System.Diagnostics;
using System.ComponentModel;
using CircuitEditor.Core.Code;
using CommunityToolkit.Mvvm.Input;

namespace CircuitEditor.App.Interaction;

internal sealed class EditorApiCard(ApiSuggestion suggestion)
{
    public string Signature { get; } = suggestion.Entry.Overloads?.FirstOrDefault()?.Signature
        ?? suggestion.Entry.Declaration ?? suggestion.Entry.Name;
    public string? Description { get; } = suggestion.Entry.Description;
    public string? VersionNotes { get; } = suggestion.Entry.VersionNotes;
    public string Parameters { get; } = string.Join(Environment.NewLine,
        suggestion.Entry.Overloads?.FirstOrDefault()?.Parameters.Select(item =>
            item.Type + " " + item.Name + (item.DefaultValue is null ? "" : " = " + item.DefaultValue)) ?? []);
    public string? ReturnType { get; } = suggestion.Entry.Overloads?.FirstOrDefault()?.ReturnType;
    public string Source { get; } = suggestion.Source is { } value
        ? string.Join(" · ", new[] { value.Id, value.Version, suggestion.Entry.Library }.Where(item => item is not null))
        : "Скетч / язык";
    public string Boards { get; } = string.Join(", ", suggestion.Entry.Boards.Select(board => board == BoardKind.Esp32 ? "ESP32" : board.ToString()));
    public string? Availability { get; } = !suggestion.Available ? "Команда недоступна для выбранной платы." :
        suggestion.MissingHeader is { } header ? $"При вставке будет добавлен #include <{header}>." : null;
    public string? Url { get; } = suggestion.Entry.DocumentationUrl;
    public IRelayCommand OpenDocumentation => new RelayCommand(OpenLink, () => Url is not null);

    private void OpenLink()
    {
        if (!Uri.TryCreate(Url, UriKind.Absolute, out var link) || link.Scheme != Uri.UriSchemeHttps)
            return;
        try
        {
            Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // Windows can have no browser association.
        }
    }
}
