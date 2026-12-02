namespace CircuitEditor.Core.Documents;

/// <summary>Описание встроенного учебного проекта.</summary>
public sealed record ProjectSample(string File, string Title, string Description, string? Keywords = null, string? ComponentId = null);
