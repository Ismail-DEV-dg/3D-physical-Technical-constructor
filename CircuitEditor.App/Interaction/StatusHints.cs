using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace CircuitEditor.App.Interaction;

public static class StatusHints
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(StatusHints), new PropertyMetadata(false, OnEnabledChanged));
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.RegisterAttached(
        "Description", typeof(string), typeof(StatusHints));
    private static readonly DependencyPropertyKey TextKey = DependencyProperty.RegisterAttachedReadOnly(
        "Text", typeof(string), typeof(StatusHints), new PropertyMetadata(""));
    public static readonly DependencyProperty TextProperty = TextKey.DependencyProperty;
    private static readonly DependencyProperty ObserverProperty = DependencyProperty.RegisterAttached(
        "Observer", typeof(ProcessInputEventHandler), typeof(StatusHints));

    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);
    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);
    public static string? GetDescription(DependencyObject element) => (string?)element.GetValue(DescriptionProperty);
    public static void SetDescription(DependencyObject element, string? value) => element.SetValue(DescriptionProperty, value);
    public static string GetText(DependencyObject element) => (string)element.GetValue(TextProperty);

    private static void OnEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is not Window window) return;
        if ((bool)args.NewValue)
        {
            var input = InputManager.Current;
            ProcessInputEventHandler observe = (_, e) =>
            {
                if (e.StagingItem.Input is MouseEventArgs mouse &&
                    mouse.RoutedEvent == Mouse.MouseMoveEvent)
                    Update(window, Mouse.DirectlyOver as DependencyObject);
            };
            window.SetValue(ObserverProperty, observe);
            input.PostProcessInput += observe;
            window.Closed += Detach;
            window.MouseLeave += Clear;
            window.Deactivated += Clear;
        }
        else Detach(window, EventArgs.Empty);
    }

    private static void Detach(object? sender, EventArgs args)
    {
        if (sender is not Window window || window.GetValue(ObserverProperty) is not ProcessInputEventHandler observe) return;
        InputManager.Current.PostProcessInput -= observe;
        window.ClearValue(ObserverProperty);
        window.Closed -= Detach;
        window.MouseLeave -= Clear;
        window.Deactivated -= Clear;
        Write(window, "");
    }

    private static void Clear(object? sender, EventArgs args)
    {
        if (sender is Window window) Write(window, "");
    }

    internal static void Report(FrameworkElement source, string? description)
    {
        if (string.Equals(GetDescription(source), description, StringComparison.Ordinal)) return;
        SetDescription(source, description);
        if (Window.GetWindow(source) is { } window && GetEnabled(window) && source.IsMouseOver)
            Update(window, Mouse.DirectlyOver as DependencyObject);
    }

    private static void Update(Window window, DependencyObject? source)
    {
        if (!window.IsActive) return;
        var owner = source is null ? null : Window.GetWindow(source);
        Write(window, owner is null || owner == window ? FindDescription(source) ?? "" : "");
    }

    private static void Write(Window window, string value)
    {
        if (GetText(window) != value) window.SetValue(TextKey, value);
    }

    internal static string? FindDescription(DependencyObject? source)
    {
        string? label = null;
        for (var element = source; element is not null; element = Parent(element))
        {
            var description = FirstLine(GetDescription(element)) ?? FirstLine(AutomationProperties.GetHelpText(element))
                ?? FirstLine(ToolTipService.GetToolTip(element));
            if (description is not null) return description;
            label ??= ControlLabel(element);
            if (label is not null && element is ButtonBase or MenuItem or Selector or TextBoxBase or ListBoxItem or TabItem)
                return label;
        }
        return label;
    }

    private static string? ControlLabel(DependencyObject element)
    {
        var name = FirstLine(AutomationProperties.GetName(element));
        return element switch
        {
            MenuItem item => name ?? FirstLine(item.Header),
            CheckBox box => Describe(name ?? FirstLine(box.Content), "Включить или выключить"),
            ToggleButton button => name ?? FirstLine(button.Content),
            ButtonBase button => name ?? FirstLine(button.Content),
            ComboBox => Describe(name, "Выбрать"),
            TextBoxBase => Describe(name, "Поле"),
            Slider => Describe(name, "Настроить"),
            ListBoxItem item => name ?? FirstLine(item.Content),
            TabItem item => name ?? FirstLine(item.Header),
            ScrollBar => "Прокрутить содержимое.",
            GridSplitter => name ?? "Потяните, чтобы изменить размер панели.",
            FrameworkElement and not Window or Hyperlink => name,
            _ => null
        };
    }

    private static string? Describe(string? name, string verb) => name is null ? null : $"{verb} «{name}»";

    private static string? FirstLine(object? value)
    {
        var text = value switch
        {
            string message => message,
            ToolTip tip => FirstLine(tip.Content),
            TextBlock block => block.Text,
            _ => null
        };
        if (string.IsNullOrWhiteSpace(text)) return null;
        var end = text.IndexOfAny(['\r', '\n']);
        return (end < 0 ? text : text[..end]).Trim();
    }

    private static DependencyObject? Parent(DependencyObject element) =>
        (element is Visual or Visual3D ? VisualTreeHelper.GetParent(element) : null) ??
        (element as FrameworkElement)?.Parent ?? (element as FrameworkContentElement)?.Parent;
}
