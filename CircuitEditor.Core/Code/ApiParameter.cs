namespace CircuitEditor.Core.Code;

/// <summary>A parameter spelled as in the target platform's public declaration.</summary>
public sealed record ApiParameter(string Type, string Name, string? DefaultValue = null);
