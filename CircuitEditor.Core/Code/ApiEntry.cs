namespace CircuitEditor.Core.Code;

/// <summary>A symbol and its overloads, scoped to its declared owner, header and boards.</summary>
public sealed record ApiEntry(string Id, string Name, ApiEntryKind Kind, IReadOnlyList<BoardKind> Boards,
    string? Owner = null, string? Header = null, string? Library = null, string? Declaration = null,
    IReadOnlyList<ApiOverload>? Overloads = null, string? Description = null, string? DocumentationUrl = null,
    bool RequiresInclude = false, bool Deprecated = false, string? ValueType = null,
    IReadOnlyList<string>? BaseTypes = null, string? VersionNotes = null);
