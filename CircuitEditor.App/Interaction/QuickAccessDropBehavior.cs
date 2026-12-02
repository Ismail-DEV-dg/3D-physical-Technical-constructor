using System.Windows;
using System.Windows.Input;

namespace CircuitEditor.App.Interaction;

public static class QuickAccessDropBehavior
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(QuickAccessDropBehavior), new PropertyMetadata(null, OnCommandChanged));

    public static void SetCommand(DependencyObject element, ICommand value) => element.SetValue(CommandProperty, value);
    public static ICommand? GetCommand(DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

    private static void OnCommandChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not UIElement target) return;
        if (args.OldValue is not null) { target.DragOver -= Over; target.Drop -= Drop; }
        if (args.NewValue is not null) { target.DragOver += Over; target.Drop += Drop; }
    }

    private static void Over(object sender, DragEventArgs args) => Handle((UIElement)sender, args, drop: false);
    private static void Drop(object sender, DragEventArgs args) => Handle((UIElement)sender, args, drop: true);

    private static void Handle(UIElement target, DragEventArgs args, bool drop)
    {
        args.Handled = true;
        args.Effects = DragDropEffects.None;
        if (PaletteDragBehavior.ActiveDrag is not { } payload ||
            args.Data.GetData(CanvasInputBehavior.DragFormat) is not string id || payload.DefinitionId != id ||
            GetCommand(target) is not { } command || !command.CanExecute(id)) return;
        args.Effects = DragDropEffects.Copy;
        if (drop) command.Execute(id);
    }
}
