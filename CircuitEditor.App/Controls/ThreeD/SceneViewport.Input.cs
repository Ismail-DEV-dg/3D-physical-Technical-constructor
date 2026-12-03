using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using CircuitEditor.Core.Scene;
using CircuitEditor.App.Interaction;

namespace CircuitEditor.App.Controls.ThreeD;

public sealed partial class SceneViewport
{
    private bool cameraConsumedLeft;

    protected override void OnPreviewMouseDown(MouseButtonEventArgs args)
    {
        hover.Observe(null);
        if (Viewport is { } target && args.ChangedButton == MouseButton.Right &&
            Keyboard.Modifiers == ModifierKeys.None)
        {
            Focus();
            var at = args.GetPosition(target);
            BeginCameraNavigation(at, args.LeftButton == MouseButtonState.Pressed);
            CaptureMouse();
            args.Handled = true;
        }
        else if (Viewport is { } viewport && args.ChangedButton == MouseButton.Left)
        {
            var at = args.GetPosition(viewport);
            if (navigation.Active)
            {
                cameraConsumedLeft = true;
                navigation.SetPan(true, at);
                args.Handled = true;
            }
            else
            {
                cameraConsumedLeft = false;
                Focus();
                StartCameraDrag(at, orbit: false);
                if (editing.Begin(at, args.ClickCount > 1)) { click.Cancel(); args.Handled = true; }
                else
                {
                    click.Begin(at.X, at.Y);
                    if (playback.BeginInteraction(at)) args.Handled = true;
                }
            }
        }
        else if (Viewport is { } view && args.ChangedButton is MouseButton.Right or MouseButton.Middle)
        {
            click.Cancel();
            StartCameraDrag(args.GetPosition(view), orbit: false);
        }
        base.OnPreviewMouseDown(args);
    }

    internal void BeginCameraNavigation(Point at, bool leftPressed)
    {
        cameraConsumedLeft = leftPressed;
        click.Cancel();
        playback.ReleaseInteraction();
        editing.InterruptForNavigation();
        StartCameraDrag(at, orbit: true);
        navigation.Begin(at, leftPressed);
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs args)
    {
        if (Viewport is { } viewport && workspace is not null)
        {
            var point = args.GetPosition(viewport);
            WheelZoom(point, args.Delta);
            if (!navigation.Active && !editing.HasGesture) hover.Observe(point);
            args.Handled = true;
        }
        base.OnPreviewMouseWheel(args);
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs args)
    {
        if (Viewport is { } target && args.ChangedButton == MouseButton.Right && navigation.Active)
        {
            var at = args.GetPosition(target);
            var showMenu = navigation.End(at);
            if (IsMouseCaptured) ReleaseMouseCapture();
            if (showMenu) Dispatcher.BeginInvoke(() => editing.Context(at));
            args.Handled = true;
        }
        else if (args.ChangedButton == MouseButton.Left && cameraConsumedLeft)
        {
            cameraConsumedLeft = false;
            if (navigation.Active && Viewport is { } view)
            {
                var at = args.GetPosition(view);
                navigation.SetPan(false, at);
                StartCameraDrag(at, orbit: true);
            }
            args.Handled = true;
        }
        else if (Viewport is { } viewport && args.ChangedButton == MouseButton.Left)
        {
            var at = args.GetPosition(viewport);
            playback.ReleaseInteraction();
            if (editing.End(at)) args.Handled = true;
            else if (click.Release(at.X, at.Y))
            {
                var node = Find(at);
                workspace?.Pick(node?.Id, node?.Layer);
                if (node?.Family == "switch" && workspace?.Simulation is { HasSession: true } sim) sim.Switch(node.Id);
            }
            if (args.RightButton == MouseButtonState.Released && args.MiddleButton == MouseButtonState.Released &&
                workspace?.Mockup is { IsEditingNote: false }) hover.Observe(at);
        }
        base.OnPreviewMouseUp(args);
    }

    protected override void OnPreviewMouseMove(MouseEventArgs args)
    {
        if (Viewport is { } viewport)
        {
            var at = args.GetPosition(viewport);
            if (!navigation.Active && args.LeftButton == MouseButtonState.Released) cameraConsumedLeft = false;
            if (navigation.Active || cameraConsumedLeft)
            {
                if (navigation.Active) MoveCameraDrag(at);
                hover.Observe(null);
                args.Handled = true;
                return;
            }
            if (args.LeftButton == MouseButtonState.Released)
                Cursor = editing.PickNoteHandle(at)?.Handle switch
                {
                    NoteResizeHandle.Right => Cursors.SizeWE,
                    NoteResizeHandle.Corner => Cursors.SizeNWSE,
                    _ => null
                };
            click.Move(at.X, at.Y);
            var idle = args.LeftButton == MouseButtonState.Released && args.RightButton == MouseButtonState.Released &&
                args.MiddleButton == MouseButtonState.Released;
            if (args.RightButton == MouseButtonState.Released && args.MiddleButton == MouseButtonState.Released &&
                !playback.IsInteracting && editing.Move(at, args.LeftButton == MouseButtonState.Pressed))
            {
                hover.Observe(idle && !editing.HasGesture && workspace?.Project?.Wiring.IsWiring == true ? at : null);
                args.Handled = true;
                return;
            }
            if (args.LeftButton == MouseButtonState.Pressed) playback.MoveKnob(at);
            hover.Observe(idle ? at : null);
        }
        base.OnPreviewMouseMove(args);
    }

    protected override void OnMouseLeave(MouseEventArgs args)
    {
        Cursor = null;
        if (!playback.IsInteracting) click.Cancel();
        editing.PointerLeft();
        hover.Observe(null);
        base.OnMouseLeave(args);
    }

    protected override void OnLostMouseCapture(MouseEventArgs args)
    {
        if (!IsMouseCaptured) navigation.Cancel();
        playback.ReleaseInteraction();
        if (editing.HasGesture) editing.Cancel();
        base.OnLostMouseCapture(args);
    }

    protected override void OnDragOver(DragEventArgs args)
    {
        if (editing.PaletteDrag(args, CanvasAction.DropPreview)) args.Handled = true;
        base.OnDragOver(args);
    }

    protected override void OnDragLeave(DragEventArgs args)
    {
        if (editing.PaletteDrag(args, CanvasAction.DropLeave)) args.Handled = true;
        base.OnDragLeave(args);
    }

    protected override void OnDrop(DragEventArgs args)
    {
        if (editing.PaletteDrag(args, CanvasAction.Drop)) args.Handled = true;
        base.OnDrop(args);
    }
}
