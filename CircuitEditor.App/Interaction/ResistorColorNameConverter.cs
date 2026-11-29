using System.Globalization;
using System.Windows.Data;

namespace CircuitEditor.App.Interaction;

public sealed class ResistorColorNameConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        "#171717" => "Чёрный",
        "#704020" => "Коричневый",
        "#D32F2F" => "Красный",
        "#F27822" => "Оранжевый",
        "#F7D12E" => "Жёлтый",
        "#238B45" => "Зелёный",
        "#2466D6" => "Синий",
        "#843DB0" => "Фиолетовый",
        "#7D8790" => "Серый",
        "#F2F2EC" => "Белый",
        "#C9A438" => "Золотой",
        "#B8BDC7" => "Серебряный",
        _ => string.Empty
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
