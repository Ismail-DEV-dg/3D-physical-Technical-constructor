using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Text.Json.Serialization;
using ApiCatalogGenerator;
using CircuitEditor.Core.Code;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: ApiCatalogGenerator <input.json> <package.json.gz>");
    return 2;
}

try
{
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };
    using var manifest = File.OpenRead(args[0]);
    var input = JsonSerializer.Deserialize<PackageInput>(manifest, options)
        ?? throw new InvalidDataException("The input manifest is empty.");
    if (input.Roots.Count == 0 || input.TranslationUnits.Count == 0 ||
        input.Source.Sha256.Length != 64 || !input.Source.Sha256.All(Uri.IsHexDigit))
        throw new InvalidDataException("Supply source roots, translation units and a pinned SHA-256.");

    ClangApi.Initialize(input.CompilerLibrary);
    Console.WriteLine(ClangApi.Text(ClangApi.clang_getClangVersion()));
    var collected = new List<ApiEntry>();
    foreach (var translation in input.TranslationUnits)
    {
        var declarations = new DeclarationReader(input, translation).Read();
        if (declarations.Count == 0)
            throw new InvalidDataException($"No API declarations in {Path.GetFileName(translation.Source)}.");
        Console.WriteLine($"{translation.Board} {Path.GetFileName(translation.Source)}: {declarations.Count}");
        collected.AddRange(declarations);
    }
    var entries = collected.GroupBy(entry => entry.Id, StringComparer.Ordinal)
        .OrderBy(group => group.Key, StringComparer.Ordinal).Select(Merge)
        .Select(entry => entry with
        {
            VersionNotes = input.Compatibility?.GetValueOrDefault(
                entry.Owner is null ? entry.Name : entry.Owner + "::" + entry.Name)
        }).ToArray();
    var package = new ApiPackage(ApiPackage.CurrentSchemaVersion, input.PackageId, input.Source, input.GeneratedOn, entries);
    var json = JsonSerializer.Serialize(package, options);
    if (Regex.IsMatch(json, @"\b[a-z]:[/\\]+(?:users|temp|documents and settings)[/\\]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        throw new InvalidDataException("The API package contains an absolute profile or temporary path.");
    using var output = File.Create(args[1]);
    using var gzip = new GZipStream(output, CompressionLevel.SmallestSize);
    gzip.Write(System.Text.Encoding.UTF8.GetBytes(json));
    Console.WriteLine($"{input.PackageId}: {collected.Count} declarations into {entries.Length} API entries.");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    if (error.InnerException is not null)
        Console.Error.WriteLine(error.InnerException.Message);
    return 1;
}

static ApiEntry Merge(IGrouping<string, ApiEntry> group)
{
    var first = group.First();
    return first with
    {
        Boards = group.SelectMany(entry => entry.Boards).Distinct().Order().ToArray(),
        Overloads = first.Overloads is null ? null : group.SelectMany(entry => entry.Overloads ?? [])
            .DistinctBy(overload => overload.Signature, StringComparer.Ordinal)
            .OrderBy(overload => overload.Parameters.Count)
            .ThenBy(overload => overload.Signature, StringComparer.Ordinal)
            .ToArray(),
        Deprecated = group.All(entry => entry.Deprecated)
    };
}
