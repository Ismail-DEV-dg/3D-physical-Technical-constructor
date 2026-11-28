namespace CircuitEditor.Core.Code;

/// <summary>Shared C++ keywords, declarations and Arduino templates used by the sketch editor.</summary>
public static class EditorLanguageCatalog
{
    private static readonly BoardKind[] Boards = Enum.GetValues<BoardKind>();

    /// <summary>Types the sketch scanner can recognize even in a partial catalog.</summary>
    public static IReadOnlySet<string> PrimitiveTypes { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "bool", "byte", "char", "char8_t", "char16_t", "char32_t", "double", "float", "int", "long",
        "short", "signed", "unsigned", "void", "wchar_t", "size_t", "uint8_t", "uint16_t", "uint32_t",
        "int8_t", "int16_t", "int32_t", "auto"
    };

    private static readonly (string Name, string Purpose)[] Directives =
    [
        ("include", "Подключает объявления из заголовочного файла."),
        ("define", "Определяет макрос или именованное значение."),
        ("undef", "Удаляет определение макроса."),
        ("if", "Включает участок исходного текста при истинном условии."),
        ("ifdef", "Включает участок, если макрос уже определён."),
        ("ifndef", "Включает участок, если макрос ещё не определён."),
        ("elif", "Проверяет следующее условие, если предыдущие ветки пропущены."),
        ("else", "Включает участок, если ни одно предыдущее условие не выполнено."),
        ("endif", "Закрывает блок условной компиляции."),
        ("pragma", "Передаёт указание компилятору; доступные параметры зависят от платы."),
        ("error", "Останавливает компиляцию с указанным сообщением."),
        ("warning", "Показывает указанное предупреждение при компиляции."),
        ("line", "Задаёт исходный номер строки для диагностики компилятора.")
    ];

    private const string Cpp11Keywords =
        "alignas alignof asm auto bool break case catch char char16_t char32_t class const constexpr " +
        "const_cast continue decltype default delete do double dynamic_cast else enum explicit export extern " +
        "false float for friend goto if inline int long mutable namespace new noexcept nullptr operator private " +
        "protected public register reinterpret_cast return short signed sizeof static static_assert static_cast " +
        "struct switch template this thread_local throw true try typedef typeid typename union unsigned using " +
        "virtual void volatile wchar_t while and and_eq bitand bitor compl not not_eq or or_eq xor xor_eq";
    private const string Cpp20Keywords = "char8_t concept consteval constinit co_await co_return co_yield requires";

    /// <summary>Returns verified language surface shared by supported platforms.</summary>
    public static IEnumerable<ApiEntry> Read()
    {
        var reference = "https://docs.arduino.cc/language-reference/";
        foreach (var (name, purpose) in Directives)
            yield return new("directive:" + name, name, ApiEntryKind.Directive, Boards,
                Declaration: "#" + name, Description: purpose, DocumentationUrl: reference);
        yield return new("macro:defined", "defined", ApiEntryKind.Macro, Boards, Declaration: "defined(NAME)",
            Description: "Проверяет наличие макроса в условии препроцессора.", DocumentationUrl: reference);

        foreach (var keyword in Cpp11Keywords.Split(' '))
            yield return new("keyword:" + keyword, keyword, ApiEntryKind.Keyword, Boards, DocumentationUrl: reference);
        foreach (var keyword in Cpp20Keywords.Split(' '))
            yield return new("keyword:" + keyword, keyword, ApiEntryKind.Keyword, [BoardKind.Esp32]);
        foreach (var snippet in EditorSnippets.All)
            yield return new("snippet:" + snippet.Name, snippet.Name, ApiEntryKind.Snippet, Boards,
                Declaration: snippet.Preview, Description: snippet.Description);
    }
}
