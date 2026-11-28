namespace CircuitEditor.Core.Code;

/// <summary>Built-in templates for common Arduino C++ constructs.</summary>
public static class EditorSnippets
{
    /// <summary>Templates use markers such as $1{name}, with $0{} for the final position.</summary>
    public static IReadOnlyList<EditorSnippet> All { get; } =
    [
        new("for", "for (инициализация; условие; шаг) { … }", "Повторяет блок для заданного диапазона.",
            "for (int $1{i} = 0; $1{i} < $2{count}; ++$1{i}) {\n  $0{}\n}"),
        new("while", "while (условие) { … }", "Повторяет блок, пока условие истинно.",
            "while ($1{condition}) {\n  $0{}\n}"),
        new("if", "if (условие) { … }", "Выполняет блок только при истинном условии.",
            "if ($1{condition}) {\n  $0{}\n}"),
        new("ifelse", "if (…) { … } else { … }", "Выбирает одну из двух веток.",
            "if ($1{condition}) {\n  $2{}\n} else {\n  $0{}\n}"),
        new("switch", "switch (значение) { case … }", "Выбирает ветку по значению.",
            "switch ($1{value}) {\n  case $2{0}:\n    $3{}\n    break;\n  default:\n    $0{}\n    break;\n}"),
        new("sketch", "void setup() · void loop()", "Создаёт каркас скетча.",
            "void setup() {\n  $1{}\n}\n\nvoid loop() {\n  $0{}\n}"),
        new("serialbegin", "Serial.begin(скорость);", "Задаёт скорость последовательного порта.",
            "Serial.begin($1{9600});$0{}"),
        new("function", "тип имя(параметры) { … }", "Создаёт функцию скетча.",
            "$1{void} $2{name}($3{}) {\n  $0{}\n}"),
        new("define", "#define ИМЯ значение", "Создаёт именованный макрос.",
            "#define $1{NAME} $2{1}$0{}"),
        new("ifdef", "#ifdef ИМЯ · #endif", "Создаёт условный блок препроцессора.",
            "#ifdef $1{NAME}\n$0{}\n#endif"),
        new("blink", "setup() и loop() для мигания", "Настраивает цифровой выход и включает мигание.",
            "const int ledPin = $1{LED_BUILTIN};\n\nvoid setup() {\n  pinMode(ledPin, OUTPUT);\n}\n\nvoid loop() {\n  digitalWrite(ledPin, HIGH);\n  delay($2{500});\n  digitalWrite(ledPin, LOW);\n  delay($2{500});$0{}\n}")
    ];
}
