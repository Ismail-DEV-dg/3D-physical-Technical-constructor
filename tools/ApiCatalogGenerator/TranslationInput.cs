using CircuitEditor.Core.Code;

namespace ApiCatalogGenerator;

internal sealed record TranslationInput(BoardKind Board, string Source, IReadOnlyList<string> Arguments,
    IReadOnlyList<string>? ExpectedWarnings = null);
