using System.Windows.Media;
using CircuitEditor.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CircuitEditor.App.ViewModels;

public sealed partial class ColorPaletteViewModel(Func<string> readColor, Action<string> applyColor,
    Action<bool>? openChanged = null) : ObservableObject
{
    [ObservableProperty] private bool isOpen;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HueBrush), nameof(SaturationBrush), nameof(DraftColor))]
    private double hue;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(DraftColor))]
    private double saturation;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SaturationBrush), nameof(DraftColor))]
    private double brightness;

    public string CurrentColor => readColor();
    public string DraftColor => ToColor(Hue, Saturation, Brightness).ToString()[3..].Insert(0, "#");
    public Brush HueBrush => new SolidColorBrush(ToColor(Hue, 1, 1));
    public Brush SaturationBrush => new LinearGradientBrush(ToColor(Hue, 0, Brightness), ToColor(Hue, 1, Brightness), 0);

    [RelayCommand] private void Open() => IsOpen = true;
    [RelayCommand] private void Cancel() => IsOpen = false;
    [RelayCommand] private void Apply()
    {
        applyColor(DraftColor);
        Refresh();
        IsOpen = false;
    }

    partial void OnIsOpenChanged(bool value)
    {
        openChanged?.Invoke(value);
        if (!value) Refresh();
        if (!value || !ComponentProperties.IsColor(CurrentColor)) return;
        var color = (Color)ColorConverter.ConvertFromString(CurrentColor);
        var red = color.R / 255d;
        var green = color.G / 255d;
        var blue = color.B / 255d;
        var maximum = Math.Max(red, Math.Max(green, blue));
        var chroma = maximum - Math.Min(red, Math.Min(green, blue));
        var sector = chroma == 0 ? 0 : maximum == red ? (green - blue) / chroma
            : maximum == green ? 2 + (blue - red) / chroma : 4 + (red - green) / chroma;
        Hue = (sector * 60 + 360) % 360;
        Saturation = maximum == 0 ? 0 : chroma / maximum;
        Brightness = maximum;
    }

    internal void Refresh() => OnPropertyChanged(nameof(CurrentColor));

    private static Color ToColor(double hue, double saturation, double brightness)
    {
        var chroma = brightness * saturation;
        var sector = hue % 360 / 60;
        var middle = chroma * (1 - Math.Abs(sector % 2 - 1));
        var (red, green, blue) = (int)sector switch
        {
            0 => (chroma, middle, 0d), 1 => (middle, chroma, 0d), 2 => (0d, chroma, middle),
            3 => (0d, middle, chroma), 4 => (middle, 0d, chroma), _ => (chroma, 0d, middle)
        };
        var floor = brightness - chroma;
        byte Channel(double value) => (byte)Math.Round((value + floor) * 255);
        return Color.FromRgb(Channel(red), Channel(green), Channel(blue));
    }
}
