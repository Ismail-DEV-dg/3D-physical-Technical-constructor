namespace ApiCatalogGenerator;

internal sealed record HeaderInput(string Directory, string SourcePrefix, string? Library = null,
    bool RequiresInclude = false, IReadOnlyList<string>? PublicHeaders = null, string? IncludeAs = null);
