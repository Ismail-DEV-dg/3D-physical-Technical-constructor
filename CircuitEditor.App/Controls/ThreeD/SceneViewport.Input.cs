using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using CircuitEditor.Core.Scene;
using CircuitEditor.App.Interaction;

namespace CircuitEditor.App.Controls.ThreeD;

public sealed partial class SceneViewport
{
    protected override void OnPreviewMouseDown(MouseButtonEventArgs args)
    {
        if (Viewport is { } viewport && args.ChangedButton == MouseButton.Left)
        {
            Focus();
            wheelAnchor = null;
            if (Camera is ProjectionCamera camera) SceneCamera.StopAnimation(camera);
            var at = args.GetPosition(viewport);
            if (editing.Begin(at)) { click.Cancel(); args.Handled = true; }
            else
            {
                click.Begin(at.X, at.Y);
                if (playback.BeginInteraction(at)) args.Handled = true;
            }
        }
        else
        {
            click.Cancel();
            contextClick.Cancel();
            if (Viewport is { } target && args.ChangedButton is MouseButton.Right or MouseButton.Middle)
            {
                Focus();
                var at = args.GetPosition(target);
                var orbit = args.ChangedButton == MouseButton.Right && Keyboard.Modifiers == ModifierKeys.None;
                StartCameraDrag(at, orbit);
                if (orbit) contextClick.Begin(at.X, at.Y);
            }
        }
        base.OnPreviewMouseDown(args);
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs args)
    {
        if (Viewport is { } viewport && workspace is not null)
        {
            if (!editing.HasGesture && !playback.IsInteracting)
                WheelZoom(args.GetPosition(viewport), args.Delta);
            args.Handled = true;
        }
        base.OnPreviewMouseWheel(args);
    }

    protected override void OnPreviewMouseUp(MouseButtonEventArgs args)
    {
        if (Viewport is { } viewport && args.ChangedButton == MouseButton.Left)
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
        }
        else if (Viewport is { } target && args.ChangedButton == MouseButton.Right)
        {
            var at = args.GetPosition(target);
            if (contextClick.Release(at.X, at.Y)) Dispatcher.BeginInvoke(() => editing.Context(at));
        }
        base.OnPreviewMouseUp(args);
    }

    protected override void OnPreviewMouseMove(MouseEventArgs args)
    {
        if (Viewport is { } viewport)
        {
            var at = args.GetPosition(viewport);
            click.Move(at.X, at.Y);
            contextClick.Move(at.X, at.Y);
            if (args.RightButton == MouseButtonState.Released && args.MiddleButton == MouseButtonState.Released &&
                !playback.IsInteracting && editing.Move(at, args.LeftButton == MouseButtonState.Pressed))
            {
                hover.Observe(null);
                args.Handled = true;
                return;
            }
            if (args.LeftButton == MouseButtonState.Pressed) playback.MoveKnob(at);
            if (args.LeftButton == MouseButtonState.Released && args.RightButton == MouseButtonState.Released &&
                args.MiddleButton == MouseButtonState.Released) hover.Observe(at);
            else hover.Observe(null);
        }
        base.OnPreviewMouseMove(args);
    }

    protected override void OnMouseLeave(MouseEventArgs args)
    {
        if (!playback.IsInteracting) click.Cancel();
        editing.PointerLeft();
        hover.Observe(null);
        base.OnMouseLeave(args);
    }

    protected override void OnLostMouseCapture(MouseEventArgs args)
    {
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
