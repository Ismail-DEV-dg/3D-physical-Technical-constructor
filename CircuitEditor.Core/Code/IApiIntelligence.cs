namespace CircuitEditor.Core.Code;

/// <summary>Provides board-aware completion and documentation for sketch editor positions.</summary>
public interface IApiIntelligence
{
    /// <summary>Returns the catalog sources available to the editor.</summary>
    IReadOnlyList<ApiSource> Sources { get; }

    /// <summary>Whether the catalog is available without waiting for its first load.</summary>
    bool IsReady { get; }

    /// <summary>Starts the first catalog load on a worker thread and waits for the index.</summary>
    Task PrepareAsync();

    /// <summary>Returns the active profile's identifiers for syntax highlighting.</summary>
    IReadOnlySet<string> Highlights(BoardKind board);

    /// <summary>Finds completion candidates in rank order.</summary>
    IReadOnlyList<ApiSuggestion> GetSuggestions(string sketch, int offset, BoardKind board, ApiQuery query,
        bool includeUnavailable = false, ApiEntryKind? filter = null);

    /// <summary>Returns information about the identifier under the supplied position.</summary>
    ApiSuggestion? QuickInfo(string sketch, int offset, BoardKind board);

    /// <summary>Reports API references that are absent from the selected board or known packages.</summary>
    IReadOnlyList<CodeProblem> DiagnoseCalls(string sketch, IReadOnlyList<CppToken> tokens, BoardKind board);
}
