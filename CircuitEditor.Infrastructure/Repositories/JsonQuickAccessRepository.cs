using System.Text.Json;
using CircuitEditor.Core.Repositories;

namespace CircuitEditor.Infrastructure.Repositories;

public sealed class JsonQuickAccessRepository : IQuickAccessRepository
{
    private readonly string path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CircuitEditor", "quick-access.json");

    public IReadOnlyList<string>? Load()
    {
        try { return JsonSerializer.Deserialize<string[]>(File.ReadAllText(path)); }
        catch (Exception error) when (JsonProjectRepository.IsDataError(error)) { return null; }
    }

    public string? Save(IReadOnlyList<string> ids)
    {
        try
        {
            AtomicFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(ids));
            return null;
        }
        catch (Exception error) when (JsonProjectRepository.IsDataError(error))
        {
            return "Не удалось сохранить быстрый доступ: " + error.Message;
        }
    }
}
