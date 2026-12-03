using System.Diagnostics;
using System.Windows;
using System.Windows.Media.Media3D;
using CircuitEditor.App.ViewModels;
using HelixToolkit.Wpf;

namespace CircuitEditor.App.Controls.ThreeD;

public sealed partial class SceneViewport
{
    private const double WheelStep = .82;
    private const int WheelDeltaPerStep = 120;
    private const double MaximumWheelSteps = 8;
    private static readonly TimeSpan WheelBurst = TimeSpan.FromMilliseconds(240);
    private Point wheelPosition;
    private Point3D? wheelAnchor;
    private long lastWheel;
    private Point3D orbitPoint;

    private double Aspect => (Viewport?.ActualWidth ?? ActualWidth) / Math.Max(1, Viewport?.ActualHeight ?? ActualHeight);

    private void MoveCamera(object? sender, SceneCameraView view)
    {
        wheelAnchor = null;
        if (Camera is ProjectionCamera camera) SceneCamera.Apply(camera, bounds, view, Aspect, true);
    }

    private void FocusSelected(object? sender, EventArgs args)
    {
        wheelAnchor = null;
        if (workspace?.SelectedId is { } id && nodes.TryGetValue(id, out var visual) && Camera is ProjectionCamera camera)
            SceneCamera.Apply(camera, visual.Node.Bounds, SceneCameraView.Fit, Aspect, true);
    }

    private void ZoomCamera(object? sender, double factor)
    {
        wheelAnchor = null;
        if (Camera is not ProjectionCamera camera) return;
        var limit = SceneCamera.ZoomLimit(camera, bounds, Aspect);
        if (factor >= 1 || !SceneCamera.RecoverDistantView(camera, bounds, Aspect, limit))
            SceneCamera.Zoom(camera, camera.Position + camera.LookDirection, factor, limit);
    }

    internal void WheelZoom(Point at, int delta)
    {
        if (editing.HasGesture || playback.IsInteracting || Camera is not ProjectionCamera camera || delta == 0) return;
        var limit = SceneCamera.ZoomLimit(camera, bounds, Aspect);
        if (delta > 0 && SceneCamera.RecoverDistantView(camera, bounds, Aspect, limit))
        {
            wheelAnchor = null;
            if (navigation.Active) orbitPoint = CameraPoint(at, camera);
            return;
        }
        var now = Stopwatch.GetTimestamp();
        if (wheelAnchor is null || (at - wheelPosition).LengthSquared > 1 || Stopwatch.GetElapsedTime(lastWheel, now) > WheelBurst)
        {
            wheelAnchor = CameraPoint(at, camera);
            wheelPosition = at;
        }
        lastWheel = now;
        var anchor = wheelAnchor.Value;
        var steps = Math.Clamp(delta / (double)WheelDeltaPerStep, -MaximumWheelSteps, MaximumWheelSteps);
        SceneCamera.Zoom(camera, anchor, Math.Pow(WheelStep, steps), limit);
        if (navigation.Active) orbitPoint = anchor;
    }

    private void StartCameraDrag(Point at, bool orbit)
    {
        wheelAnchor = null;
        if (Camera is not ProjectionCamera camera) return;
        SceneCamera.StopAnimation(camera);
        if (orbit) orbitPoint = CameraPoint(at, camera);
    }

    private void MoveCameraDrag(Point at)
    {
        if (Camera is not ProjectionCamera camera || Viewport is not { } viewport) return;
        var delta = navigation.Move(at);
        if (delta.LengthSquared == 0) return;
        wheelAnchor = null;
        if (navigation.Panning)
            orbitPoint += SceneCamera.Pan(camera, delta, viewport.ActualWidth, orbitPoint);
        else
            SceneCamera.Orbit(camera, orbitPoint, delta);
    }

    private Point3D CameraPoint(Point at, ProjectionCamera camera)
    {
        var center = camera.Position + camera.LookDirection;
        return Viewport is { } viewport ? picking.FindPoint(viewport, at) ??
            Viewport3DHelper.UnProject(viewport, at, center, camera.LookDirection) ?? center : center;
    }
}
