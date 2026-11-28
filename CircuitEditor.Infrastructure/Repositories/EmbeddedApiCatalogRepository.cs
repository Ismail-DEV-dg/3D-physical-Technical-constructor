using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using CircuitEditor.Core.Code;
using CircuitEditor.Core.Repositories;

namespace CircuitEditor.Infrastructure.Repositories;

public sealed class EmbeddedApiCatalogRepository : IApiCatalogRepository
{
    private const string ResourcePrefix = "CircuitEditor.Infrastructure.Data.ApiCatalog.";
    private const string OptionalManifest = "CircuitEditor.Infrastructure.Data.optional-api-packs.json";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Lazy<IReadOnlyList<ApiPackage>> packages;

    public EmbeddedApiCatalogRepository() : this(Path.Combine(AppContext.BaseDirectory, "ApiPacks")) { }

    internal EmbeddedApiCatalogRepository(string optionalFolder) => packages = new(() => ReadPackages(optionalFolder));

    public IReadOnlyList<ApiPackage> Load() => packages.Value;

    private static IReadOnlyList<ApiPackage> ReadPackages(string optionalFolder)
    {
        var assembly = typeof(EmbeddedApiCatalogRepository).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                && name.EndsWith(".json.gz", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(name => ReadPackage(assembly, name))
            .Concat(ReadOptional(assembly, optionalFolder))
            .ToArray();
    }

    private static ApiPackage ReadPackage(Assembly assembly, string name)
    {
        using var resource = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidDataException($"Нет встроенного каталога {name}.");
        return ReadCompressed(resource, name);
    }

    private static IEnumerable<ApiPackage> ReadOptional(Assembly assembly, string folder)
    {
        if (!Directory.Exists(folder))
            yield break;
        using var manifest = assembly.GetManifestResourceStream(OptionalManifest);
        if (manifest is null)
            yield break;
        var entries = JsonSerializer.Deserialize<OptionalApiPackage[]>(manifest, JsonOptions) ?? [];
        foreach (var known in entries)
        {
            var path = Path.Combine(folder, known.Id + ".json.gz");
            var package = ReadVerifiedOptional(path, known);
            if (package is not null)
                yield return package;
        }
    }

    private static ApiPackage? ReadVerifiedOptional(string path, OptionalApiPackage entry)
    {
        try
        {
            using var file = File.OpenRead(path);
            if (!Convert.ToHexString(SHA256.HashData(file)).Equals(entry.Sha256, StringComparison.OrdinalIgnoreCase))
                return null;
            file.Position = 0;
            var package = ReadCompressed(file, entry.Id);
            return package.Id == entry.Id ? package : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static ApiPackage ReadCompressed(Stream source, string name)
    {
        using var data = new GZipStream(source, CompressionMode.Decompress);
        var package = JsonSerializer.Deserialize<ApiPackage>(data, JsonOptions);
        return package is { SchemaVersion: ApiPackage.CurrentSchemaVersion }
            ? package
            : throw new InvalidDataException($"Неизвестная версия каталога {name}.");
    }
}
