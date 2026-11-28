namespace CircuitEditor.Core.Code;

/// <summary>The identifier and import context around a sketch editor location.</summary>
public sealed record ApiQuery(int Start, string Prefix, string? Receiver = null, bool Includes = false, bool Directive = false);
