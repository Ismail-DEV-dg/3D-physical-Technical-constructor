using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using CircuitEditor.App.Controls;
using CircuitEditor.App.ViewModels;

namespace CircuitEditor.App.Interaction;

// Input adapter only: coordinate conversion, selection and edits belong to the ViewModel.
public static class CanvasInputBehavior
{
    public const string DragFormat = "CircuitEditor.ComponentDefinitionId";
    private static readonly DependencyProperty ContextPressProperty = DependencyProperty.RegisterAttached(
        "ContextPress", typeof(Point?), typeof(CanvasInputBehavior));
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(CanvasInputBehavior), new PropertyMetadata(null, OnCommandChanged));
    public static void SetCommand(DependencyObject element, ICommand value) => element.SetValue(CommandProperty, value);
    public static ICommand? GetCommand(DependencyObject element) => (ICommand?)element.GetValue(CommandProperty);

    private static void OnCommandChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not FrameworkElement element) return;
        if (args.OldValue is not null)
        {
            element.SizeChanged -= SizeChanged; element.MouseDown -= Down; element.MouseMove -= Move; element.MouseUp -= Up;
            element.MouseWheel -= Wheel; element.KeyDown -= KeyDown;
            element.Drop -= Drop; element.DragOver -= DragOver; element.DragLeave -= DragLeave; element.LostMouseCapture -= LostCapture;
        }
        if (args.NewValue is null) return;
        element.Focusable = true;
        element.SizeChanged += SizeChanged; element.MouseDown += Down; element.MouseMove += Move; element.MouseUp += Up;
        element.MouseWheel += Wheel; element.KeyDown += KeyDown;
        element.Drop += Drop; element.DragOver += DragOver; element.DragLeave += DragLeave; element.LostMouseCapture += LostCapture;
    }

    private static void SizeChanged(object sender,SizeChangedEventArgs e)=>Send((FrameworkElement)sender,new(CanvasAction.Resize,e.NewSize.Width,e.NewSize.Height));
    private static void Send(FrameworkElement element, CanvasInput input)
    {
        var command = GetCommand(element);
        if (command?.CanExecute(input) == true) command.Execute(input);
    }

    private static CanvasInput Pointer(FrameworkElement element, MouseEventArgs args, CanvasAction action, int delta = 0)
    {
        var point = args.GetPosition(element);
        var windowPoint = args.GetPosition((IInputElement?)Window.GetWindow(element) ?? element);
        return new CanvasInput(action, point.X, point.Y, delta,
            Keyboard.Modifiers.HasFlag(ModifierKeys.Control), WindowPointer: new(windowPoint.X, windowPoint.Y));
    }

    private static void Down(object sender, MouseButtonEventArgs args)
    {
        var element = (FrameworkElement)sender;
        element.Focus();
        element.CaptureMouse();
        var input = Pointer(element, args, CanvasAction.Down);
        if (args.ChangedButton == MouseButton.Right && element is BreadboardSurface)
            element.SetValue(ContextPressProperty, (Point?)args.GetPosition(element));
        Send(element, input with { DoubleClick = args.ClickCount == 2, RightClick = args.ChangedButton == MouseButton.Right, Pan = args.ChangedButton is MouseButton.Middle or MouseButton.Right
            || Keyboard.IsKeyDown(Key.Space) });
        args.Handled = true;
    }

    private static void Move(object sender, MouseEventArgs args) =>
        Send((FrameworkElement)sender, Pointer((FrameworkElement)sender, args, CanvasAction.Move));

    private static void Up(object sender, MouseButtonEventArgs args)
    {
        var element = (FrameworkElement)sender;
        Send(element, Pointer(element, args, CanvasAction.Up));
        element.LostMouseCapture -= LostCapture;
        element.ReleaseMouseCapture();
        element.LostMouseCapture += LostCapture;
        if (args.ChangedButton == MouseButton.Right && element is BreadboardSurface surface)
            OpenContextMenu(surface, args.GetPosition(surface));
        args.Handled = true;
    }

    private static void OpenContextMenu(BreadboardSurface surface, Point point)
    {
        var press = surface.GetValue(ContextPressProperty) as Point?;
        surface.ClearValue(ContextPressProperty);
        if (press is not { } start || Math.Abs(start.X - point.X) > SystemParameters.MinimumHorizontalDragDistance ||
            Math.Abs(start.Y - point.Y) > SystemParameters.MinimumVerticalDragDistance ||
            surface.Scene is not { IsEditingNote: false } scene) return;
        var (colors, board) = scene.ContextAt(point.X, point.Y);
        if (colors is null && board is null) return;
        var menu = new ContextMenu { PlacementTarget = surface, Placement = PlacementMode.MousePoint };
        var item = colors is not null ? new MenuItem { Header = "Изменить цвет" }
            : new MenuItem { Header = "Удалить макетную плату", Command = board!.RemoveCommand,
                ToolTip = "Провода к отверстиям удалятся. Детали останутся на холсте." };
        if (colors is not null)
            item.Click += (_, _) => surface.Dispatcher.BeginInvoke(new Action(() => colors.OpenCommand.Execute(null)));
        menu.Items.Add(item);
        menu.IsOpen = true;
    }

    private static void LostCapture(object sender, MouseEventArgs args) =>
        Send((FrameworkElement)sender, new CanvasInput(CanvasAction.Cancel));

    private static void Wheel(object sender, MouseWheelEventArgs args)
    {
        var element = (FrameworkElement)sender;
        Send(element, Pointer(element, args, CanvasAction.Wheel, args.Delta));
        args.Handled = true;
    }

    private static void KeyDown(object sender, KeyEventArgs args)
    {
        CanvasAction? action = args.Key switch
        {
            Key.R when Keyboard.Modifiers == ModifierKeys.None => CanvasAction.Rotate,
            Key.Delete => CanvasAction.Delete,
            Key.Escape => CanvasAction.Cancel,
            Key.A when Keyboard.Modifiers == ModifierKeys.Control => CanvasAction.SelectAll,
            _ => null
        };
        if (action is null) return;
        Send((FrameworkElement)sender, new CanvasInput(action.Value));
        args.Handled = true;
    }

    private static void DragOver(object sender, DragEventArgs args)
    {
        var element = (FrameworkElement)sender;
        args.Effects = DragDropEffects.None;
        if (element.AllowDrop && Payload(args) is { } payload)
        {
            var point = args.GetPosition(element);
            payload.CurrentRotation = () => (element as Controls.BreadboardSurface)?.Scene?.PalettePreview?.Pose.Rotation;
            payload.RefreshTarget = ended => Send(element, new CanvasInput(ended ? CanvasAction.DropLeave : CanvasAction.DropPreview,
                point.X, point.Y, DefinitionId: payload.DefinitionId, PlacementRotation: payload.Rotation));
            payload.RefreshTarget(false);
            args.Effects = DragDropEffects.Copy;
        }
        args.Handled = true;
    }

    private static void DragLeave(object sender, DragEventArgs args)
    {
        if (Payload(args) is not { } payload) return;
        payload.RefreshTarget = null;
        payload.CurrentRotation = null;
        Send((FrameworkElement)sender, new CanvasInput(CanvasAction.DropLeave));
    }

    private static void Drop(object sender, DragEventArgs args)
    {
        var element = (FrameworkElement)sender;
        if (!element.AllowDrop || Payload(args) is not { } payload) return;
        var point = args.GetPosition(element);
        Send(element, new CanvasInput(CanvasAction.Drop, point.X, point.Y, DefinitionId: payload.DefinitionId,
            PlacementRotation: payload.Rotation));
        element.Focus();
        args.Handled = true;
    }

    private static PaletteDragPayload? Payload(DragEventArgs args) =>
        PaletteDragBehavior.ActiveDrag is { } payload && args.Data.GetData(DragFormat) is string id && id == payload.DefinitionId
            ? payload : null;
}
