using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using CircuitEditor.Core.Scene;
using HelixToolkit.Wpf;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed class ScenePicking(Visual3D root, IReadOnlyDictionary<Guid, SceneVisualNode> nodes)
{
    private readonly ScenePickIndex<Visual3D> picks = new();

    public void Add(SceneVisualNode node)
    {
        picks.Set(node.Body, node.Node.Id);
        foreach (var child in node.Body.Children) picks.Set(child, node.Node.Id);
    }

    public void Remove(SceneVisualNode node)
    {
        picks.Remove(node.Body);
        foreach (var child in node.Body.Children) picks.Remove(child);
    }

    public SceneNode? Find(Viewport3D viewport, Point at) => Hit(viewport, at)?.Node;

    public Point3D? FindPoint(Viewport3D viewport, Point at, bool ignoreWires = false)
    {
        if (Hit(viewport, at, ignoreWires) is not { } hit) return null;
        return Viewport3DHelper.GetTransform(viewport, hit.Mesh.VisualHit)?.Transform(hit.Mesh.PointHit);
    }

    private (SceneNode Node, RayMeshGeometry3DHitTestResult Mesh)? Hit(Viewport3D viewport, Point at, bool ignoreWires = false)
    {
        (SceneNode Node, RayMeshGeometry3DHitTestResult Mesh)? result = null;
        var distance = double.PositiveInfinity;
        VisualTreeHelper.HitTest(viewport, Filter, Record, new PointHitTestParameters(at));
        return result;

        HitTestFilterBehavior Filter(DependencyObject candidate) =>
            candidate is Visual3D visual && visual != root && picks.Find(visual) is null
                ? HitTestFilterBehavior.ContinueSkipSelfAndChildren : HitTestFilterBehavior.Continue;

        HitTestResultBehavior Record(HitTestResult hit)
        {
            if (hit is RayMeshGeometry3DHitTestResult mesh && mesh.DistanceToRayOrigin < distance &&
                picks.Find(mesh.VisualHit) is { } id && nodes.TryGetValue(id, out var node) &&
                !(ignoreWires && node.Node.Layer == SceneLayer.Wire))
            {
                distance = mesh.DistanceToRayOrigin;
                result = (node.Node, mesh);
            }
            return HitTestResultBehavior.Continue;
        }
    }
}
