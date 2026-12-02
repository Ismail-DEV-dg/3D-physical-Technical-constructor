namespace CircuitEditor.Core.Repositories;

/// <summary>Хранит список ярлыков макета отдельно от проектов.</summary>
public interface IQuickAccessRepository
{
    /// <summary>Возвращает сохранённый список или null для нового профиля.</summary>
    IReadOnlyList<string>? Load();

    /// <summary>Записывает список, возвращая сообщение при ошибке.</summary>
    string? Save(IReadOnlyList<string> ids);
}
