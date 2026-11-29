using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace CircuitEditor.App.Controls;

public sealed class SaturationPlane : FrameworkElement
{
    public static readonly DependencyProperty TintProperty = DependencyProperty.Register(nameof(Tint), typeof(Brush),
        typeof(SaturationPlane), new FrameworkPropertyMetadata(Brushes.Red, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SaturationProperty = Axis(nameof(Saturation));
    public static readonly DependencyProperty BrightnessProperty = Axis(nameof(Brightness));
    private static readonly Brush WhiteFade = Fade(Colors.White, Color.FromArgb(0, 255, 255, 255), 0);
    private static readonly Brush BlackFade = Fade(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90);

    public Brush Tint { get => (Brush)GetValue(TintProperty); set => SetValue(TintProperty, value); }
    public double Saturation { get => (double)GetValue(SaturationProperty); set => SetValue(SaturationProperty, value); }
    public double Brightness { get => (double)GetValue(BrightnessProperty); set => SetValue(BrightnessProperty, value); }

    protected override void OnRender(DrawingContext context)
    {
        var bounds = new Rect(RenderSize);
        context.DrawRoundedRectangle(Tint, null, bounds, 8, 8);
        context.DrawRoundedRectangle(WhiteFade, null, bounds, 8, 8);
        context.DrawRoundedRectangle(BlackFade, null, bounds, 8, 8);
        var marker = new Point(6 + Saturation * Math.Max(0, ActualWidth - 12),
            6 + (1 - Brightness) * Math.Max(0, ActualHeight - 12));
        context.DrawEllipse(null, new Pen(Brushes.Black, 3), marker, 5, 5);
        context.DrawEllipse(null, new Pen(Brushes.White, 1.5), marker, 5, 5);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs args)
    {
        CaptureMouse();
        Pick(args.GetPosition(this));
        args.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        if (IsMouseCaptured && args.LeftButton == MouseButtonState.Pressed) Pick(args.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs args)
    {
        Pick(args.GetPosition(this));
        ReleaseMouseCapture();
        args.Handled = true;
    }

    private void Pick(Point point)
    {
        SetCurrentValue(SaturationProperty, Math.Clamp((point.X - 6) / Math.Max(1, ActualWidth - 12), 0, 1));
        SetCurrentValue(BrightnessProperty, Math.Clamp(1 - (point.Y - 6) / Math.Max(1, ActualHeight - 12), 0, 1));
    }

    private static DependencyProperty Axis(string name) => DependencyProperty.Register(name, typeof(double),
        typeof(SaturationPlane), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender |
            FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private static Brush Fade(Color from, Color to, double angle)
    {
        var brush = new LinearGradientBrush(from, to, angle);
        brush.Freeze();
        return brush;
    }
}
