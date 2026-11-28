namespace CircuitEditor.Core.Code;

/// <summary>One callable form of an API symbol.</summary>
public sealed record ApiOverload(string Signature, string ReturnType, IReadOnlyList<ApiParameter> Parameters,
    bool Deprecated = false);
