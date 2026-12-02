using System.Windows.Input;
using CircuitEditor.Core.Documents;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CircuitEditor.App.ViewModels;

public sealed partial class ProjectSampleViewModel(ProjectSample sample, ICommand openCommand) : ObservableObject
{
    public ProjectSample Sample { get; } = sample;
    public ICommand OpenCommand { get; } = openCommand;
    public string Title => Sample.Title;
    public string Description => Sample.Description;
    [ObservableProperty] private bool matchesSearch = true;

    internal void MatchSearch(string[] terms)
    {
        var searchable = $"{Title} {Description} {Sample.Keywords} {Sample.File}".Replace('ё', 'е').Replace('Ё', 'Е');
        MatchesSearch = terms.All(term => searchable.Contains(term, StringComparison.OrdinalIgnoreCase));
    }
}
