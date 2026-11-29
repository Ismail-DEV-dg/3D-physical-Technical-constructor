using System.Globalization;
using System.Windows.Data;

namespace CircuitEditor.App.Interaction;

internal sealed class ShortcutKeysConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string hint && hint.LastIndexOf(" · ", StringComparison.Ordinal) is >= 0 and var index
            ? hint[(index + 3)..].Replace(" (на холсте)", "", StringComparison.Ordinal) : "";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
