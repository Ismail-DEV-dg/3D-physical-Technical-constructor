using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using CircuitEditor.Core.Code;
using CircuitEditor.Core.Repositories;

namespace CircuitEditor.Infrastructure.Repositories;

public sealed class EmbeddedApiCatalogRepository : IApiCatalogRepository
{
    private const string ResourcePrefix = "CircuitEditor.Infrastructure.Data.ApiCatalog.";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Lazy<IReadOnlyList<ApiPackage>> packages = new(ReadPackages);

    public IReadOnlyList<ApiPackage> Load() => packages.Value;

    private static IReadOnlyList<ApiPackage> ReadPackages()
    {
        var assembly = typeof(EmbeddedApiCatalogRepository).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                && name.EndsWith(".json.gz", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(name => ReadPackage(assembly, name))
            .ToArray();
    }

    private static ApiPackage ReadPackage(Assembly assembly, string name)
    {
        using var resource = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException($"Нет встроенного каталога {name}.");
        using var data = new GZipStream(resource, CompressionMode.Decompress);
        var package = JsonSerializer.Deserialize<ApiPackage>(data, JsonOptions);
        return package is { SchemaVersion: ApiPackage.CurrentSchemaVersion }
            ? package
            : throw new InvalidDataException($"Неизвестная версия каталога {name}.");
    }
}
