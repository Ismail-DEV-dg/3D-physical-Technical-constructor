using System.Text.RegularExpressions;
using CircuitEditor.Core.Repositories;

namespace CircuitEditor.Core.Code;

/// <summary>Indexes embedded catalogs lazily and interprets completion context in an Arduino sketch.</summary>
public sealed partial class ApiIntelligence(IApiCatalogRepository repository) : IApiIntelligence
{
    private const int MaximumSuggestions = 100;
    private readonly Lazy<ApiSearchIndex> catalog = new(() => new ApiSearchIndex(repository.Load()));

    /// <inheritdoc />
    public IReadOnlyList<ApiSource> Sources => catalog.Value.Sources;

    /// <inheritdoc />
    public bool IsReady => catalog.IsValueCreated;

    /// <inheritdoc />
    public Task PrepareAsync() => IsReady ? Task.CompletedTask : Task.Run(() => catalog.Value);

    /// <inheritdoc />
    public IReadOnlySet<string> Highlights(BoardKind board) => catalog.Value.HighlightNames[board];

    /// <inheritdoc />
    public IReadOnlyList<ApiSuggestion> GetSuggestions(string sketch, int offset, BoardKind board, ApiQuery query,
        bool includeUnavailable = false, ApiEntryKind? filter = null)
    {
        var index = catalog.Value;
        var imported = ReadImports(sketch);
        var local = query is { Includes: false, Directive: false }
            ? SketchApiSymbols.Read(CppTokenScanner.Scan(sketch), offset, board, index.KnownTypes).ToArray() : [];
        var owners = query.Receiver is null ? null : ResolveOwners(query.Receiver, local, index, board);
        var items = owners is not null ? index.GetMembers(owners) :
            query.Includes ? index.Headers : query.Directive ? index.Directives : index.GetRoot(query.Prefix);
        var localItems = query is { Includes: false, Directive: false, Receiver: null }
            ? local.Select(entry => (entry, (ApiSource?)null)) : [];
        return items.Concat(localItems).Where(item => filter is null || item.Item1.Kind == filter)
            .Select(item => Score(item.Item1, item.Item2, board, imported, query.Prefix))
            .OfType<ApiSuggestion>().Where(item => item.Available || includeUnavailable)
            .OrderByDescending(item => item.Rank)
            .ThenBy(item => item.Entry.Name, StringComparer.OrdinalIgnoreCase)
            .DistinctBy(item => (item.Entry.Name, item.Entry.Kind, item.Entry.Library))
            .Take(MaximumSuggestions).ToArray();
    }

    /// <inheritdoc />
    public ApiSuggestion? QuickInfo(string sketch, int offset, BoardKind board)
    {
        var end = Math.Clamp(offset, 0, sketch.Length);
        while (end < sketch.Length && ApiCompletionContext.IsIdentifierChar(sketch[end]))
            end++;
        var query = ApiCompletionContext.At(sketch, end);
        if (query.Prefix.Length == 0 || end == 0)
            return null;
        return GetSuggestions(sketch, offset, board, query, includeUnavailable: true)
            .FirstOrDefault(item => item.Entry.Name == query.Prefix && item.Entry.Kind != ApiEntryKind.Snippet);
    }

    /// <inheritdoc />
    public IReadOnlyList<CodeProblem> DiagnoseCalls(string sketch, IReadOnlyList<CppToken> tokens, BoardKind board)
    {
        var index = catalog.Value;
        // Preprocessor branches and libraries outside the catalog can declare names the editor cannot verify.
        var unknownIncludes = ReadImports(sketch).Except(index.Headers.Select(item => item.Item1.Name),
            StringComparer.Ordinal).Any();
        var hasBranches = tokens.Any(token => token.Text == "#") &&
            (sketch.Contains("#if", StringComparison.Ordinal) || sketch.Contains("# if", StringComparison.Ordinal));
        if (hasBranches)
            return [];
        var local = SketchApiSymbols.Read(tokens, sketch.Length, board, index.KnownTypes)
            .Select(entry => entry.Name).ToHashSet(StringComparer.Ordinal);
        var found = new List<CodeProblem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i + 1 < tokens.Count; i++)
        {
            var token = tokens[i];
            var previous = i > 0 ? tokens[i - 1].Text : "";
            if (tokens[i + 1].Text != "(" || previous is "." or ":" or ">" ||
                !char.IsAsciiLetter(token.Text[0]) && token.Text[0] != '_' || local.Contains(token.Text) ||
                index.KnownTypes.Contains(previous))
                continue;
            var symbols = index.GetNamed(token.Text).Where(entry => entry.Owner is null).ToArray();
            if (symbols.Length != 0 && symbols.All(entry => !entry.Boards.Contains(board)) && seen.Add(token.Text))
                found.Add(new($"{token.Text} недоступен для выбранной платы.", token.Line, token.Column,
                    "Warning", "CODE_API_BOARD"));
            else if (symbols.Length == 0 && !unknownIncludes && previous is "{" or ";" && seen.Add(token.Text))
                found.Add(new($"Редактор не нашёл объявление {token.Text}. Проверьте имя или подключение заголовка.",
                    token.Line, token.Column, "Info", "CODE_API_UNKNOWN"));
        }
        return found;
    }

    private static IReadOnlySet<string> ResolveOwners(string receiver, ApiEntry[] local, ApiSearchIndex index, BoardKind board)
    {
        var localBinding = local.FirstOrDefault(entry => entry.Name == receiver);
        var owner = localBinding?.ValueType
            ?? index.GetNamed(receiver).FirstOrDefault(entry => entry.Boards.Contains(board) && entry.ValueType is not null)?.ValueType;
        if (owner is null && localBinding is null && index.HasOwner(receiver))
            owner = receiver;
        return owner is null ? new HashSet<string>(StringComparer.Ordinal) : index.GetOwnerChain(owner);
    }

    private static ApiSuggestion? Score(ApiEntry entry, ApiSource? source, BoardKind board,
        IReadOnlySet<string> imported, string prefix)
    {
        var rank = Match(entry.Name, prefix);
        if (rank < 0)
            return null;
        var available = entry.Boards.Contains(board);
        var missingHeader = entry is { RequiresInclude: true, Header: { } header } && !imported.Contains(header) ? header : null;
        if (entry.Id.StartsWith("sketch:", StringComparison.Ordinal))
            rank += 16;
        if (entry.Description is not null && entry.Kind != ApiEntryKind.Snippet)
            rank += 5;
        if (missingHeader is null)
            rank += 3;
        if (entry.Deprecated)
            rank -= 1;
        if (available)
            rank += 20;
        return new(entry, source, available, missingHeader, rank);
    }

    private static int Match(string name, string prefix)
    {
        if (prefix.Length == 0)
            return 1;
        if (name.Equals(prefix, StringComparison.OrdinalIgnoreCase))
            return 100;
        if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return 70;
        var initial = char.ToUpperInvariant(name[0]) == char.ToUpperInvariant(prefix[0]) ? 1 : 0;
        for (var i = 1; initial != 0 && i < name.Length && initial < prefix.Length; i++)
        {
            if ((char.IsUpper(name[i]) && char.IsLower(name[i - 1]) || name[i - 1] == '_') &&
                char.ToUpperInvariant(name[i]) == char.ToUpperInvariant(prefix[initial]))
                initial++;
        }
        if (initial == prefix.Length)
            return 30;
        var matched = 0;
        foreach (var character in name)
        {
            if (char.ToUpperInvariant(character) == char.ToUpperInvariant(prefix[matched]) && ++matched == prefix.Length)
                return 10;
        }
        return -1;
    }

    private static HashSet<string> ReadImports(string sketch) =>
        Include().Matches(sketch).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    [GeneratedRegex("^[\\t ]*#[\\t ]*include[\\t ]*[<\"]([^>\"\\r\\n]+)[>\"]", RegexOptions.Multiline)]
    private static partial Regex Include();
}
