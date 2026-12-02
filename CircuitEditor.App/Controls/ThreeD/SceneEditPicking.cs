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

    internal static Point3D RenderPoint(ScenePoint point) => new(point.X, -point.Y, point.Z);

    internal LayoutPoint? Unproject(Point point, double height = 0) =>
        owner.Viewport is { } viewport &&
        Viewport3DHelper.UnProject(viewport, point, new(0, 0, height), new(0, 0, 1)) is { } world
            ? new(world.X, -world.Y) : null;

    internal Point Project(ScenePoint point) => Viewport3DHelper.Point3DtoPoint2D(owner.Viewport, RenderPoint(point));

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
                var screen = ToScreen(transform, world);
                var endpoint = node.Layer == SceneLayer.Breadboard
                    ? WireEndpoint.Hole(node.Id, contact.Id) : WireEndpoint.Contact(node.Id, contact.Id);
                return (Endpoint: endpoint, Distance: (screen - point).LengthSquared, Depth: Depth(world));
            }))
            .Where(hit => hit.Distance <= ContactRadius * ContactRadius && hit.Depth > 0)
            .OrderBy(hit => hit.Distance).ThenBy(hit => hit.Depth).Select(hit => hit.Endpoint).ToArray();
    }

    internal ScenePoint? Anchor(WireEndpoint endpoint) =>
        owner.SceneNodes.TryGetValue(endpoint.OwnerId, out var visual) &&
        visual.Node.Contacts.FirstOrDefault(contact => contact.Id == endpoint.TerminalId) is { } contact
            ? visual.Node.Pose.World(contact.Position) : null;

    internal IReadOnlyList<(SceneNode Node, ScenePoint OnPath)> WiresAt(Point point)
    {
        if (owner.Viewport is not { } viewport) return [];
        var transform = Viewport3DHelper.GetTotalTransform(viewport);
        var result = new List<(SceneNode Node, ScenePoint OnPath, double Distance)>();
        foreach (var node in VisibleNodes.Where(node => node.Layer == SceneLayer.Wire && node.Path.Length >= 2))
        {
            var best = WireRadius * WireRadius;
            ScenePoint? nearest = null;
            var previous = ToScreen(transform, node.Path[0]);
            for (var i = 1; i < node.Path.Length; i++)
            {
                var next = ToScreen(transform, node.Path[i]);
                var vector = next - previous;
                var offset = point - previous;
                var t = vector.LengthSquared > 0 ? Math.Clamp(Vector.Multiply(offset, vector) / vector.LengthSquared, 0, 1) : 0;
                var distance = (previous + vector * t - point).LengthSquared;
                if (distance <= best)
                {
                    var a = node.Path[i - 1];
                    var b = node.Path[i];
                    var world = new ScenePoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
                    if (Depth(world) > 0) { nearest = world; best = distance; }
                }
                previous = next;
            }
            if (nearest is { } hit) result.Add((node, hit, best));
        }
        return result.OrderBy(hit => hit.Distance).ThenBy(hit => Depth(hit.OnPath))
            .Select(hit => (hit.Node, hit.OnPath)).ToArray();
    }

    private static Point ToScreen(Matrix3D transform, ScenePoint point)
    {
        var projected = transform.Transform(RenderPoint(point));
        return new(projected.X, projected.Y);
    }

    internal ScenePoint RoutePoint(SceneNode node, LayoutPoint point) => node.Path.MinBy(p =>
        (p.X - point.X) * (p.X - point.X) + (p.Y - point.Y) * (p.Y - point.Y)) with { X = point.X, Y = point.Y };

    private double Depth(ScenePoint point) => owner.Camera is ProjectionCamera camera
        ? Vector3D.DotProduct(RenderPoint(point) - camera.Position, camera.LookDirection) : 1;
}
