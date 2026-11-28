namespace CircuitEditor.Core.Code;

/// <summary>A versioned collection of API entries from an independently verifiable source.</summary>
public sealed record ApiPackage(int SchemaVersion, string Id, ApiSource Source, DateOnly GeneratedOn,
    IReadOnlyList<ApiEntry> Entries, IReadOnlyList<ApiReferencePage>? ReferencePages = null)
{
    /// <summary>The package format understood by the sketch editor.</summary>
    public const int CurrentSchemaVersion = 1;
}
