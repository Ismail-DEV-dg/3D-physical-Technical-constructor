namespace CircuitEditor.Core.Code;

/// <summary>Versioned provenance of declarations taken from a source tree.</summary>
public sealed record ApiSource(string Id, string Version, string Sha256, string Url, string License);
