using System.Windows;
using System.Windows.Input;

namespace CircuitEditor.App.Interaction;

public static class StartupDismissBehavior
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(StartupDismissBehavior), new PropertyMetadata(false, OnEnabledChanged));

    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);
    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);

    private static void OnEnabledChanged(DependencyObject target, DependencyPropertyChangedEventArgs change)
    {
        if (target is not FrameworkElement root || change.NewValue is not true) return;
        root.PreviewMouseLeftButtonDown += (_, args) =>
        {
            if (Dismiss(root)) args.Handled = true;
        };
        Window? owner = null;
        KeyEventHandler escape = (_, args) =>
        {
            if (args.Key == Key.Escape && Dismiss(root)) args.Handled = true;
        };
        root.Loaded += (_, _) =>
        {
            owner = Window.GetWindow(root);
            owner?.AddHandler(UIElement.PreviewKeyDownEvent, escape, handledEventsToo: true);
        };
        root.Unloaded += (_, _) =>
        {
            owner?.RemoveHandler(UIElement.PreviewKeyDownEvent, escape);
            owner = null;
        };
    }

    private static bool Dismiss(FrameworkElement root)
    {
        if (root.FindName("Intro") is not FrameworkElement { IsVisible: true }) return false;
        root.Visibility = Visibility.Collapsed;
        return true;
    }
}
