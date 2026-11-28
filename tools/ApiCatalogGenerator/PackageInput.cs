using CircuitEditor.Core.Code;

namespace ApiCatalogGenerator;

internal sealed record PackageInput(string CompilerLibrary, string PackageId, ApiSource Source, DateOnly GeneratedOn,
    IReadOnlyList<HeaderInput> Roots, IReadOnlyList<TranslationInput> TranslationUnits,
    IReadOnlyDictionary<string, string>? Compatibility = null);
