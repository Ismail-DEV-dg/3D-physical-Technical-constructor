namespace CircuitEditor.Core.Code;

/// <summary>An editor template with numbered fields enclosed in braces.</summary>
public sealed record EditorSnippet(string Name, string Preview, string Description, string Template);
