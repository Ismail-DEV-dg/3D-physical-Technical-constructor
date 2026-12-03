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
        if (Camera is ProjectionCamera camera)
            SceneCamera.Zoom(camera, camera.Position + camera.LookDirection, factor);
    }

    private void WheelZoom(Point at, int delta)
    {
        if (workspace is null || Camera is not ProjectionCamera camera || delta == 0) return;
        var now = Stopwatch.GetTimestamp();
        if (wheelAnchor is null || (at - wheelPosition).LengthSquared > 1 || Stopwatch.GetElapsedTime(lastWheel, now) > WheelBurst)
        {
            wheelAnchor = CameraPoint(at, camera);
            wheelPosition = at;
        }
        lastWheel = now;
        SceneCamera.Zoom(camera, wheelAnchor.Value, Math.Pow(WheelStep, delta / (double)WheelDeltaPerStep));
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
