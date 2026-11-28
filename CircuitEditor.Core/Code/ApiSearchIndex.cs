namespace CircuitEditor.Core.Code;

internal sealed class ApiSearchIndex
{
    private readonly ILookup<string, (ApiEntry Entry, ApiSource? Source)> named;
    private readonly ILookup<string, (ApiEntry Entry, ApiSource? Source)> members;
    private readonly ILookup<char, (ApiEntry Entry, ApiSource? Source)> rootByCharacter;

    internal ApiSearchIndex(IReadOnlyList<ApiPackage> packages)
    {
        Sources = packages.Select(package => package.Source).ToArray();
        var reference = packages.SelectMany(package => package.ReferencePages ?? []).ToLookup(
            page => page.Title.TrimEnd('(', ')'), StringComparer.OrdinalIgnoreCase);
        var entries = packages.SelectMany(package => package.Entries.Select(entry => (Entry: entry, Source: (ApiSource?)package.Source)))
            .Concat(EditorLanguageCatalog.Read().Select(entry => (Entry: entry, Source: (ApiSource?)null)))
            .Select(item => (Entry: Document(item.Entry, reference), item.Source)).ToArray();
        named = entries.ToLookup(item => item.Entry.Name, StringComparer.Ordinal);
        members = entries.Where(item => item.Entry.Owner is not null)
            .ToLookup(item => item.Entry.Owner!, StringComparer.Ordinal);
        KnownTypes = entries.Where(item => item.Entry.Kind is ApiEntryKind.Class or ApiEntryKind.Type)
            .Select(item => item.Entry.Name).Concat(EditorLanguageCatalog.PrimitiveTypes).ToHashSet(StringComparer.Ordinal);
        HighlightNames = Enum.GetValues<BoardKind>().ToDictionary(board => board, board =>
            (IReadOnlySet<string>)entries.Where(item => item.Entry.Boards.Contains(board)
                && item.Entry.Kind is not (ApiEntryKind.Directive or ApiEntryKind.Header or ApiEntryKind.Snippet)
                && item.Entry.Name.All(ApiCompletionContext.IsIdentifierChar))
                .Select(item => item.Entry.Name).ToHashSet(StringComparer.Ordinal));
        Root = entries.Where(item => item.Entry.Owner is null && item.Entry.Kind is not (ApiEntryKind.Header or ApiEntryKind.Directive))
            .ToArray();
        rootByCharacter = Root.SelectMany(item => item.Entry.Name.ToUpperInvariant().Distinct(),
            (item, character) => (item, character)).ToLookup(item => item.character, item => item.item);
        Directives = entries.Where(item => item.Entry.Kind == ApiEntryKind.Directive).ToArray();
        Headers = entries.Where(item => item.Entry.Header is not null)
            .GroupBy(item => item.Entry.Header!, StringComparer.Ordinal).Select(group =>
            {
                var first = group.First();
                return (new ApiEntry("header:" + group.Key, group.Key, ApiEntryKind.Header,
                    group.SelectMany(item => item.Entry.Boards).Distinct().ToArray(), Library: first.Entry.Library,
                    DocumentationUrl: first.Entry.DocumentationUrl), first.Source);
            }).ToArray();
    }

    internal IReadOnlyList<ApiSource> Sources { get; }
    internal IReadOnlySet<string> KnownTypes { get; }
    internal IReadOnlyDictionary<BoardKind, IReadOnlySet<string>> HighlightNames { get; }
    private IReadOnlyList<(ApiEntry Entry, ApiSource? Source)> Root { get; }
    internal IReadOnlyList<(ApiEntry, ApiSource?)> Directives { get; }
    internal IReadOnlyList<(ApiEntry, ApiSource?)> Headers { get; }

    internal bool HasOwner(string name) => members.Contains(name);
    internal IEnumerable<(ApiEntry, ApiSource?)> GetRoot(string prefix) =>
        prefix.Length == 0 ? Root : rootByCharacter[char.ToUpperInvariant(prefix[0])];
    internal IEnumerable<ApiEntry> GetNamed(string name) => named[name].Select(item => item.Entry);
    internal IEnumerable<(ApiEntry, ApiSource?)> GetMembers(IEnumerable<string> owners) =>
        owners.SelectMany(owner => members[owner]);

    internal IReadOnlySet<string> GetOwnerChain(string owner)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        var remaining = new Queue<string>();
        remaining.Enqueue(owner.TrimEnd(' ', '*', '&'));
        while (remaining.TryDequeue(out var name))
        {
            if (!found.Add(name))
                continue;
            foreach (var candidate in GetNamed(name))
            {
                foreach (var parent in candidate.BaseTypes ?? [])
                    remaining.Enqueue(parent);
                if (candidate is { Kind: ApiEntryKind.Type, ValueType.Length: > 0 })
                    remaining.Enqueue(candidate.ValueType);
            }
        }
        return found;
    }

    private static ApiEntry Document(ApiEntry entry, ILookup<string, ApiReferencePage> reference)
    {
        ApiReferencePage? page = entry.Owner switch
        {
            "String" => reference[entry.Name].FirstOrDefault(item => item.Section.Contains("/String/", StringComparison.Ordinal)),
            "TwoWire" => reference[entry.Name].FirstOrDefault(item => item.Section.EndsWith("/Wire", StringComparison.Ordinal)),
            "SPIClass" => reference[entry.Name].FirstOrDefault(item => item.Section.EndsWith("/SPI", StringComparison.Ordinal)),
            "HardwareSerial" or "Print" or "Stream" => reference[entry.Name]
                .FirstOrDefault(item => item.Section.EndsWith("/Serial", StringComparison.Ordinal)),
            null when entry.Library is null => reference[entry.Name]
                .FirstOrDefault(item => item.Section.Count(character => character == '/') == 1),
            _ => null
        };
        return entry with
        {
            DocumentationUrl = page?.Url ?? entry.DocumentationUrl,
            Description = entry.Description ?? ArduinoApiDescriptions.Find(entry)
        };
    }
}
