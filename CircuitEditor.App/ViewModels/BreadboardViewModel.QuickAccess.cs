using CircuitEditor.Core.Repositories;
using CommunityToolkit.Mvvm.Input;

namespace CircuitEditor.App.ViewModels;

public sealed partial class BreadboardViewModel
{
    private readonly IQuickAccessRepository? quickAccess;
    private readonly List<string> quickIds;

    public IReadOnlyList<PaletteItemViewModel> QuickAccessItems => quickIds
        .Select(id => id == PaletteItemViewModel.BreadboardId ? new PaletteItemViewModel(null) :
            Project.PaletteLibrary.FirstOrDefault(definition => definition.Id == id) is { } definition
                ? new PaletteItemViewModel(definition) : null)
        .OfType<PaletteItemViewModel>().ToArray();

    private bool CanAddQuickItem(string? id) => id is not null && !quickIds.Contains(id) &&
        (id == PaletteItemViewModel.BreadboardId || Project.PaletteLibrary.Any(definition => definition.Id == id));

    [RelayCommand(CanExecute = nameof(CanAddQuickItem))]
    private void AddQuickItem(string? id)
    {
        if (!CanAddQuickItem(id)) return;
        quickIds.Add(id!);
        SaveQuickAccess();
    }

    [RelayCommand]
    private void RemoveQuickItem(string? id)
    {
        if (id is not null && quickIds.Remove(id)) SaveQuickAccess();
    }

    private void SaveQuickAccess()
    {
        OnPropertyChanged(nameof(QuickAccessItems));
        if (quickAccess?.Save(quickIds) is { } error) Project.StatusMessage = error;
    }
}
