namespace CircuitEditor.Core.Code;

/// <summary>A candidate together with its current availability and documentation source.</summary>
public sealed record ApiSuggestion(ApiEntry Entry, ApiSource? Source, bool Available, string? MissingHeader, int Rank);
