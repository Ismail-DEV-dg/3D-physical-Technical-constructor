using CircuitEditor.App.Services;
using CircuitEditor.Core.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CircuitEditor.App.ViewModels;

public sealed partial class ErrorHelpViewModel : ObservableObject
{
    private readonly IErrorDocumentationService documentation;
    private readonly IClipboardService clipboard;
    private readonly Func<string>? readLicense;
    private readonly Func<string>? readApiSources;
    private readonly GuideLibrary library;
    private DiagnosticArticle? previousError;
    private string section = "home";

    public ErrorHelpViewModel(IErrorDocumentationService documentation, IClipboardService clipboard,
        GuideLibrary? library = null, string? libraryError = null, Func<string>? readLicense = null,
        Func<string>? readApiSources = null)
    {
        this.documentation = documentation;
        this.clipboard = clipboard;
        this.readLicense = readLicense;
        this.readApiSources = readApiSources;
        this.library = library ?? new();
        Guide = new(this.library, clipboard);
        LibraryError = libraryError ?? "";
    }

    public GuideBrowserViewModel Guide { get; }
    public string LibraryError { get; }
    [ObservableProperty] private string search = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ArticleText)), NotifyPropertyChangedFor(nameof(HasRelatedComponent)),
        NotifyPropertyChangedFor(nameof(HasRelatedApplication))]
    private DiagnosticArticle? selected;
    [ObservableProperty] private string feedback = "";

    public bool IsHome => section == "home";
    public bool IsErrors => section == "errors";
    public bool IsGuide => !IsHome && !IsErrors;
    public bool IsAbout => section is "about" or "license";
    public bool HasRelatedComponent => Selected?.ComponentGuideId is not null;
    public bool HasRelatedApplication => Selected?.ApplicationGuideId is not null;
    public string Heading => section switch
    {
        "errors" => "Ошибки и способы исправления",
        "nano" => "Пособие по Arduino Nano",
        "uno" => "Пособие по Arduino Uno",
        "esp32" => "Пособие по ESP32 DevKit",
        "application" => "Руководство по Circuit Editor",
        "workflow" => "Рабочие сценарии Circuit Editor",
        "about" => "О приложении",
        "license" => "Версия и лицензии",
        "lessons" => "Первые уроки Arduino",
        _ => "Справка Circuit Editor"
    };

    public IReadOnlyList<DiagnosticArticle> Articles => documentation.Articles.Where(a =>
        Search.Contains("[" + a.Code + "]", StringComparison.OrdinalIgnoreCase) || Search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(term =>
            (a.Code + " " + a.Title + " " + a.Cause + " " + a.Fix + " " + string.Join(" ", a.Keywords))
                .Contains(term, StringComparison.OrdinalIgnoreCase))).ToArray();

    public string CountSummary => $"Найдено статей: {Articles.Count}";
    public string ArticleText => Selected is { } article
        ? $"{article.Title}\nКод: {article.Code}\n\nПочему возникает\n{article.Cause}\n\nКак исправить\n{article.Fix}"
        : "По запросу ничего не найдено. Попробуйте код ошибки или название компонента.";

    partial void OnSearchChanged(string value)
    {
        OnPropertyChanged(nameof(Articles));
        OnPropertyChanged(nameof(CountSummary));
        if (Selected is null || !Articles.Contains(Selected)) Selected = Articles.FirstOrDefault();
    }

    public void SelectCode(string? code)
    {
        OpenSection("errors");
        if (code is not null) Selected = documentation.Resolve(code);
    }

    [RelayCommand]
    public void OpenSection(string name)
    {
        previousError = null;
        Navigate(name);
    }

    private void Navigate(string name, string? chapter = null)
    {
        section = name;
        Feedback = "";
        OnPropertyChanged(nameof(IsHome));
        OnPropertyChanged(nameof(IsErrors));
        OnPropertyChanged(nameof(IsGuide));
        OnPropertyChanged(nameof(IsAbout));
        OnPropertyChanged(nameof(Heading));
        if (IsErrors) { Search = ""; Selected = Articles.FirstOrDefault(); }
        if (name == "about" && readApiSources is not null)
            Guide.Open([.. library.Chapters("application"),
                new("api-sources", "Источники API", readApiSources())], "about");
        else if (name == "about") Guide.Open("application", "about");
        else if (name == "license")
            Guide.Open([new("version", "Версия и зависимости", AboutInformation.Describe()),
                new("license", "Лицензия MIT", readLicense?.Invoke() ?? "Текст лицензии недоступен.")]);
        else if (IsGuide) Guide.Open(name, chapter ?? (name == "application" ? "quick" : null));
    }

    [RelayCommand]
    private void OpenRelated(string name)
    {
        if (Selected is not { } article) return;
        var chapter = name == "application" ? article.ApplicationGuideId : article.ComponentGuideId;
        if (chapter is null) return;
        previousError = article;
        Navigate(name, chapter);
    }

    [RelayCommand]
    private void Back()
    {
        if (previousError is { } article)
        {
            SelectCode(article.Code);
            return;
        }

        if (section == "license") OpenSection("about");
        else if (IsHome) Close();
        else OpenSection("home");
    }

    public event EventHandler? CloseRequested;
    public event EventHandler? FocusSearchRequested;
    [RelayCommand] private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);
    [RelayCommand] private void FocusSearch() => FocusSearchRequested?.Invoke(this, EventArgs.Empty);
    [RelayCommand] private void Copy() => Feedback = clipboard.TryCopy(ArticleText, out var error)
        ? "Статья скопирована." : error ?? "Не удалось скопировать.";
}
