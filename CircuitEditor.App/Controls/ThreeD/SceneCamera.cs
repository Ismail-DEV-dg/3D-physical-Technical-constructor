using System.Windows;
using System.Windows.Media.Media3D;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Scene;
using HelixToolkit.Wpf;

namespace CircuitEditor.App.Controls.ThreeD;

internal static class SceneCamera
{
    private const double AnimationMilliseconds = 260;
    private const double FitMargin = 1.18;
    private const double MinimumRadius = 6;
    private const double MinimumZoomDepth = 3;
    private const double MaximumZoomDistance = 100_000;
    private const double SceneZoomMargin = 5;
    private const double DegreesPerDip = .35;
    private const double MaximumPitch = 89;

    public static void Apply(ProjectionCamera camera, SceneBounds bounds, SceneCameraView view, double aspect, bool animated)
    {
        var minimum = SceneMeshes.Point(bounds.Min);
        var maximum = SceneMeshes.Point(bounds.Max);
        var center = minimum + (maximum - minimum) * .5;
        var direction = view switch
        {
            SceneCameraView.Top => new Vector3D(0, 0, -1),
            SceneCameraView.Front => new Vector3D(0, 1, -.33),
            SceneCameraView.Isometric => new Vector3D(-1, 1, -1),
            SceneCameraView.Fit => camera.LookDirection,
            _ => new Vector3D(.34, .72, -1)
        };
        if (direction.LengthSquared == 0) direction = new(0, 0, -1);
        direction.Normalize();
        var up = view == SceneCameraView.Fit ? camera.UpDirection :
            view == SceneCameraView.Top || view == SceneCameraView.Initial ? new Vector3D(0, 1, 0) : new(0, 0, 1);
        var fieldOfView = camera is PerspectiveCamera perspective ? perspective.FieldOfView : 45;
        var horizontal = fieldOfView * Math.PI / 360;
        var vertical = Math.Atan(Math.Tan(horizontal) / Math.Max(.1, aspect));
        var right = Vector3D.CrossProduct(direction, up);
        right.Normalize();
        up = Vector3D.CrossProduct(right, direction);
        var tanX = Math.Tan(horizontal);
        var tanY = Math.Tan(vertical);
        var distance = MinimumRadius;
        var half = (maximum - minimum) / 2;
        foreach (var x in new[] { -half.X, half.X })
            foreach (var y in new[] { -half.Y, half.Y })
                foreach (var z in new[] { -half.Z, half.Z })
                {
                    var corner = new Vector3D(x, y, z);
                    var depth = Vector3D.DotProduct(corner, direction);
                    var horizontalFit = Math.Abs(Vector3D.DotProduct(corner, right)) / tanX;
                    var verticalFit = Math.Abs(Vector3D.DotProduct(corner, up)) / tanY;
                    distance = Math.Max(distance, Math.Max(horizontalFit, verticalFit) * FitMargin - depth);
                }
        var look = direction * distance;
        if (animated) camera.AnimateTo(center - look, look, up, AnimationMilliseconds);
        else
        {
            camera.Position = center - look;
            camera.LookDirection = look;
            camera.UpDirection = up;
        }
    }

    internal static double ZoomLimit(ProjectionCamera camera, SceneBounds bounds, double aspect)
    {
        var diagonal = (SceneMeshes.Point(bounds.Max) - SceneMeshes.Point(bounds.Min)).Length;
        var preferred = Math.Max(60, diagonal * SceneZoomMargin * Math.Max(1, aspect));
        return Math.Clamp(preferred, MinimumZoomDepth,
            Math.Min(MaximumZoomDistance, Math.Max(MinimumZoomDepth, camera.FarPlaneDistance * .5)));
    }

    internal static bool RecoverDistantView(ProjectionCamera camera, SceneBounds bounds, double aspect, double limit)
    {
        var center = SceneMeshes.Point(bounds.Min) + (SceneMeshes.Point(bounds.Max) - SceneMeshes.Point(bounds.Min)) * .5;
        if ((camera.Position - center).Length <= limit * 1.25 &&
            (camera is not OrthographicCamera orthographic || orthographic.Width <= limit)) return false;
        StopAnimation(camera);
        var fit = TryAxes(camera, out _, out _, out _) ? SceneCameraView.Fit : SceneCameraView.Initial;
        Apply(camera, bounds, fit, aspect, animated: false);
        if (camera is OrthographicCamera recovered)
            recovered.Width = 2 * camera.LookDirection.Length * Math.Tan(Math.PI / 8);
        return true;
    }

    internal static void Zoom(ProjectionCamera camera, Point3D anchor, double factor, double maximumDistance = MaximumZoomDistance)
    {
        var direction = camera.LookDirection;
        var distance = direction.Length;
        if (!double.IsFinite(distance) || distance <= 0 || !double.IsFinite(factor) || factor <= 0) return;
        direction /= distance;
        var offset = anchor - camera.Position;
        var depth = Vector3D.DotProduct(offset, direction);
        if (!double.IsFinite(depth) || depth <= 0) return;
        StopAnimation(camera);
        if (camera is OrthographicCamera orthographic)
        {
            var nextWidth = Math.Clamp(orthographic.Width * factor, MinimumZoomDepth, maximumDistance);
            var lateral = offset - direction * depth;
            camera.Position += lateral * (1 - nextWidth / orthographic.Width);
            orthographic.Width = nextWidth;
            return;
        }
        var minimum = Math.Max(MinimumZoomDepth, camera.NearPlaneDistance * 1.5);
        var lower = Math.Min(1, minimum / depth);
        var upper = Math.Max(1, maximumDistance / depth);
        var scale = Math.Clamp(factor, lower, upper);
        camera.Position = anchor - offset * scale;
        camera.LookDirection = direction * Math.Clamp(distance * scale, minimum, Math.Max(minimum, maximumDistance));
    }

    internal static void StopAnimation(ProjectionCamera camera)
    {
        if (!camera.HasAnimatedProperties) return;
        var position = camera.Position;
        var direction = camera.LookDirection;
        var up = camera.UpDirection;
        camera.BeginAnimation(ProjectionCamera.PositionProperty, null);
        camera.BeginAnimation(ProjectionCamera.LookDirectionProperty, null);
        camera.BeginAnimation(ProjectionCamera.UpDirectionProperty, null);
        camera.Position = position;
        camera.LookDirection = direction;
        camera.UpDirection = up;
    }

    internal static Vector3D Pan(ProjectionCamera camera, Vector delta, double viewportWidth, Point3D anchor)
    {
        if (viewportWidth <= 0 || !TryAxes(camera, out var forward, out var right, out var up)) return default;
        var depth = Math.Max(MinimumZoomDepth, Vector3D.DotProduct(anchor - camera.Position, forward));
        var width = camera switch
        {
            PerspectiveCamera perspective => 2 * depth * Math.Tan(perspective.FieldOfView * Math.PI / 360),
            OrthographicCamera orthographic => orthographic.Width,
            _ => depth
        };
        var shift = (up * delta.Y - right * delta.X) * (width / viewportWidth);
        camera.Position += shift;
        return shift;
    }

    internal static void Orbit(ProjectionCamera camera, Point3D anchor, Vector delta)
    {
        if (!TryAxes(camera, out var forward, out var right, out _)) return;
        var worldUp = new Vector3D(0, 0, 1);
        var pitch = Math.Asin(Math.Clamp(forward.Z, -1, 1)) * 180 / Math.PI;
        var elevation = -delta.Y * DegreesPerDip;
        if (Math.Abs(pitch + elevation) > MaximumPitch && Math.Abs(pitch + elevation) >= Math.Abs(pitch))
            elevation = Math.Abs(pitch) >= MaximumPitch ? 0 : Math.CopySign(MaximumPitch, pitch + elevation) - pitch;
        var transform = Matrix3D.Identity;
        if (elevation != 0) transform.Rotate(new Quaternion(right, elevation));
        if (delta.X != 0) transform.Rotate(new Quaternion(worldUp, -delta.X * DegreesPerDip));
        camera.Position = anchor + transform.Transform(camera.Position - anchor);
        camera.LookDirection = transform.Transform(camera.LookDirection);
        camera.UpDirection = transform.Transform(camera.UpDirection);
    }

    private static bool TryAxes(ProjectionCamera camera, out Vector3D forward, out Vector3D right, out Vector3D up)
    {
        forward = camera.LookDirection;
        right = Vector3D.CrossProduct(forward, camera.UpDirection);
        up = default;
        if (!(forward.LengthSquared > 0) || !(right.LengthSquared > 0)) return false;
        forward.Normalize();
        right.Normalize();
        up = Vector3D.CrossProduct(right, forward);
        return true;
    }
}
