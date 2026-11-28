namespace CircuitEditor.Core.Code;

/// <summary>A reference article identified by its published title and section.</summary>
public sealed record ApiReferencePage(string Title, string Section, string Url);
