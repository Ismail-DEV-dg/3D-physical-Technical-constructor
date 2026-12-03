namespace CircuitEditor.Core.Models;

/// <summary>Текстовая подпись в физических координатах макета.</summary>
public sealed record MockupNote
{
    /// <summary>Максимальная длина подписи.</summary>
    public const int MaximumLength = 160;
    /// <summary>Исходный размер шрифта в миллиметрах.</summary>
    public const double DefaultFontSize = 2.3;
    /// <summary>Границы физического размера шрифта.</summary>
    public const double MinimumFontSize = 1.5, MaximumFontSize = 12;
    /// <summary>Границы горизонтального растяжения.</summary>
    public const double MinimumWidthScale = .5, MaximumWidthScale = 3;
    /// <summary>Исходный цвет подписи.</summary>
    public const string DefaultColor = "#EAF3F1";

    /// <summary>Создаёт подпись на холсте.</summary>
    public MockupNote(double x, double y, string text, double fontSize = DefaultFontSize,
        double widthScale = 1, string color = DefaultColor)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || string.IsNullOrWhiteSpace(text) ||
            text.Length > MaximumLength || text.Contains('\r') || text.Contains('\n') ||
            !(fontSize is >= MinimumFontSize and <= MaximumFontSize) ||
            !(widthScale is >= MinimumWidthScale and <= MaximumWidthScale) || !ComponentProperties.IsColor(color))
            throw new ArgumentException("Некорректная текстовая подпись на макете.");

        X = x;
        Y = y;
        Text = text;
        FontSize = fontSize;
        WidthScale = widthScale;
        Color = color.ToUpperInvariant();
    }

    /// <summary>Горизонтальная координата в миллиметрах.</summary>
    public double X { get; }
    /// <summary>Вертикальная координата в миллиметрах.</summary>
    public double Y { get; }
    /// <summary>Текст подписи.</summary>
    public string Text { get; }
    /// <summary>Размер шрифта в миллиметрах.</summary>
    public double FontSize { get; }
    /// <summary>Множитель ширины штрихов и интервалов.</summary>
    public double WidthScale { get; }
    /// <summary>Цвет текста в формате #RRGGBB.</summary>
    public string Color { get; }
}
