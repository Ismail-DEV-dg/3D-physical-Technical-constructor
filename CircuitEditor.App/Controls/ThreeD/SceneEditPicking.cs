using System.Windows;
using System.Windows.Media.Media3D;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Scene;
using CircuitEditor.Core.Wiring;
using HelixToolkit.Wpf;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed class SceneEditPicking(SceneViewport owner)
{
    private const double ContactRadius = 8;
    private const double WireRadius = 7;
    private const double MinimumWirePlaneSlope = .17;

    internal static Point3D RenderPoint(ScenePoint point) => new(point.X, -point.Y, point.Z);

    internal LayoutPoint? Unproject(Point point, double height = 0) =>
        owner.Viewport is { } viewport &&
        Viewport3DHelper.UnProject(viewport, point, new(0, 0, height), new(0, 0, 1)) is { } world
            ? new(world.X, -world.Y) : null;

    internal Point Project(ScenePoint point) => Viewport3DHelper.Point3DtoPoint2D(owner.Viewport, RenderPoint(point));

    internal LayoutPoint? UnprojectWire(Point point, double height) => UnprojectPlane(point, height);

    internal LayoutPoint? UnprojectPlane(Point point, double height) =>
        owner.Viewport is { } viewport && Viewport3DHelper.Point2DtoPoint3D(viewport, point, out var near, out var far)
            ? IntersectWirePlane(near, far - near, height) : null;

    internal static LayoutPoint? IntersectWirePlane(Point3D origin, Vector3D ray, double height)
    {
        if (!(Math.Abs(ray.Z) >= MinimumWirePlaneSlope * ray.Length) || ray.Z == 0) return null;
        var distance = (height - origin.Z) / ray.Z;
        if (!double.IsFinite(distance) || distance < 0) return null;
        var point = origin + ray * distance;
        return double.IsFinite(point.X) && double.IsFinite(point.Y) ? new(point.X, -point.Y) : null;
    }

    private IEnumerable<SceneNode> VisibleNodes => owner.SceneNodes.Values.Select(visual => visual.Node)
        .Where(node => owner.Workspace?.Layers.Shows(node.Layer) == true);

    internal IReadOnlyList<WireEndpoint> ContactsAt(Point point)
    {
        if (owner.Viewport is not { } viewport) return [];
        var transform = Viewport3DHelper.GetTotalTransform(viewport);
        return VisibleNodes.Where(node => !node.Contacts.IsEmpty)
            .SelectMany(node => node.Contacts.Select(contact =>
            {
                var world = node.Pose.World(contact.Position);
                var mouth = SceneWirePath.Mouth(world, contact.IsSocket);
                var screen = ToScreen(transform, mouth);
                var endpoint = node.Layer == SceneLayer.Breadboard
                    ? WireEndpoint.Hole(node.Id, contact.Id) : WireEndpoint.Contact(node.Id, contact.Id);
                return (Endpoint: endpoint, Distance: (screen - point).LengthSquared, Depth: Depth(mouth));
            }))
            .Where(hit => hit.Distance <= ContactRadius * ContactRadius && hit.Depth > 0)
            .OrderBy(hit => hit.Distance).ThenBy(hit => hit.Depth).Select(hit => hit.Endpoint).ToArray();
    }

    internal (ScenePoint Tip, bool IsSocket)? Terminal(WireEndpoint endpoint) =>
        owner.SceneNodes.TryGetValue(endpoint.OwnerId, out var visual) &&
        visual.Node.Contacts.FirstOrDefault(contact => contact.Id == endpoint.TerminalId) is { } contact
            ? (visual.Node.Pose.World(contact.Position), contact.IsSocket) : null;

    internal ScenePoint? Anchor(WireEndpoint endpoint) => Terminal(endpoint) is { } terminal
        ? SceneWirePath.Mouth(terminal.Tip, terminal.IsSocket) : null;

    internal IReadOnlyList<(SceneNode Node, ScenePoint OnPath, int Span)> WiresAt(Point point)
    {
        if (owner.Viewport is not { } viewport) return [];
        var transform = Viewport3DHelper.GetTotalTransform(viewport);
        var result = new List<(SceneNode Node, ScenePoint OnPath, int Span, double Distance)>();
        foreach (var node in VisibleNodes.Where(node => node.Layer == SceneLayer.Wire && node.Path.Length >= 2))
        {
            var best = WireRadius * WireRadius;
            ScenePoint? nearest = null;
            var span = 0;
            var previous = ToScreen(transform, node.Path[0]);
            var nearDepth = Depth(node.Path[0]);
            for (var i = 1; i < node.Path.Length; i++)
            {
                var next = ToScreen(transform, node.Path[i]);
                var farDepth = Depth(node.Path[i]);
                var vector = next - previous;
                var offset = point - previous;
                var t = vector.LengthSquared > 0 ? Math.Clamp(Vector.Multiply(offset, vector) / vector.LengthSquared, 0, 1) : 0;
                var distance = (previous + vector * t - point).LengthSquared;
                if (distance < best && nearDepth > 0 && farDepth > 0)
                {
                    var a = node.Path[i - 1];
                    var b = node.Path[i];
                    var ratio = owner.Camera is PerspectiveCamera
                        ? t * nearDepth / ((1 - t) * farDepth + t * nearDepth) : t;
                    nearest = new(a.X + (b.X - a.X) * ratio, a.Y + (b.Y - a.Y) * ratio, a.Z + (b.Z - a.Z) * ratio);
                    span = node.WireRoute?.SpanIndices[i - 1] ?? 0;
                    best = distance;
                }
                previous = next;
                nearDepth = farDepth;
            }
            if (nearest is { } hit) result.Add((node, hit, span, best));
        }
        return result.OrderBy(hit => hit.Distance).ThenBy(hit => Depth(hit.OnPath))
            .Select(hit => (hit.Node, hit.OnPath, hit.Span)).ToArray();
    }

    private static Point ToScreen(Matrix3D transform, ScenePoint point)
    {
        var projected = transform.Transform(RenderPoint(point));
        return new(projected.X, projected.Y);
    }

    private double Depth(ScenePoint point) => owner.Camera is ProjectionCamera camera
        ? Vector3D.DotProduct(RenderPoint(point) - camera.Position, camera.LookDirection) : 1;
}
