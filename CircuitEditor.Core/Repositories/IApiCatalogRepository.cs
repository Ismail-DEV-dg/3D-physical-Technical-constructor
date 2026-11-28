using CircuitEditor.Core.Code;

namespace CircuitEditor.Core.Repositories;

/// <summary>Loads the versioned API packages installed with the sketch editor.</summary>
public interface IApiCatalogRepository
{
    /// <summary>Loads each available package once.</summary>
    IReadOnlyList<ApiPackage> Load();
}
