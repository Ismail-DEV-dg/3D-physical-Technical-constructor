using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Scene;
using CircuitEditor.Core.Wiring;
using HelixToolkit.Wpf;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed partial class SceneEditing
{
    private readonly LinesVisual3D wirePreview = new() { Thickness = 6, DepthOffset = .0005 };
    private Guid? replacedWire;
    private SceneWirePath? committedPreview;
    private static readonly Color SelectedWireInk = Color.FromRgb(107, 225, 255);

    internal bool ReplacesWire(Guid id) => replacedWire == id;

    internal void PointerLeft()
    {
        if (!HasGesture && owner.Workspace?.Mockup?.SelectedNote is null &&
            owner.Workspace?.Project?.Wiring is { PreviewStart: not null } or { Selected: null })
            ClearPreview();
    }

    private void ReplaceWire(Guid? id)
    {
        if (id == replacedWire) return;
        var previous = replacedWire;
        replacedWire = id;
        if (previous is { } old) owner.RefreshWireVisibility(old);
        if (id is { } current) owner.RefreshWireVisibility(current);
        if (id is null) committedPreview = null;
    }

    internal void SceneUpdated()
    {
        if (!moving) ReplaceWire(null);
        RefreshAdorners();
    }

    private WireEndpoint? WireTarget(Point point) => Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)
        ? null : picking.ContactsAt(point).FirstOrDefault();

    private void PlaceWirePoint(ProjectViewModel project, Point screen)
    {
        var editor = project.Wiring;
        if (WireTarget(screen) is { } contact && WireGeometry.Resolve(project.Model, contact) is { } position)
        {
            editor.PickContact(contact, position, orthogonal: true);
            return;
        }
        if (editor.PreviewStart is not { } start || !editor.IsStraight)
        {
            project.StatusMessage = "Щёлкните точно по контакту или отверстию.";
            return;
        }
        if (DraftPoint(start, screen) is { } bend) editor.ExtendRoute(bend, addPoint: true);
        else project.StatusMessage = "Для задания изгиба поверните камеру или выберите «Сверху».";
    }

    private LayoutPoint? DraftPoint(WireEndpoint start, Point screen) =>
        owner.Workspace?.WireProfile is { } style && picking.Anchor(start) is { } mouth
            ? picking.UnprojectWire(screen, SceneWirePath.RoutingHeight(mouth, mouth, style)) : null;

    private LayoutPoint? WireDragPoint(SceneNode node, Point screen) =>
        node.WireRoute is { } route ? picking.UnprojectWire(screen - wireGrabOffset, route.Height) : null;

    private bool IsTerminalVertex(SceneNode node) =>
        vertex is { } index && node.WireRoute is { } route && (index == 0 || index == route.Vertices.Length - 1);

    private void UpdateWireDrag(WireEditorViewModel editor, SceneNode node, Point screen)
    {
        var terminal = editor.SpatialStart || editor.SpatialEnd;
        editor.UpdateSpatialWireEdit(terminal ? null : WireDragPoint(node, screen),
            terminal ? picking.ContactsAt(screen).FirstOrDefault() : null);
    }

    private bool DrawWirePreview(ThreeDViewModel vm, Point screen, List<ScenePoint> guides)
    {
        if (vm.Project is not { } project || vm.WireProfile is not { } style || !vm.ShowWires) return false;
        var editor = project.Wiring;
        if (editor.PreviewStart is { } start && picking.Terminal(start) is { } origin)
        {
            var target = WireTarget(screen);
            var terminal = target is null ? null : picking.Terminal(target);
            if (terminal is null && DraftPoint(start, screen) is { } free)
            {
                var aligned = editor.ExtendRoute(free, addPoint: false) ?? free;
                terminal = (new(aligned.X, aligned.Y, SceneWirePath.Mouth(origin.Tip, origin.IsSocket).Z), false);
            }
            if (terminal is { } tip)
            {
                var end = new LayoutPoint(tip.Tip.X, tip.Tip.Y);
                var bends = target is null ? editor.DraftNodes : editor.SpatialRouteTo(end);
                var path = target is null || target == start
                    ? SceneWirePath.Build(origin.Tip, tip.Tip, bends, editor.IsStraight, style, origin.IsSocket, tip.IsSocket)
                    : SceneWireClearance.Arrange(origin.Tip, tip.Tip, bends, editor.IsStraight, style, origin.IsSocket, tip.IsSocket,
                        EarlierWireRoutes(project));
                var valid = target is null || WireGeometry.Validate(project.Model, start, target) is null;
                ShowWire(path, valid ? Accepted : Rejected);
                if (target is not null) Marker(guides, path.Vertices[^1], .9);
                if (editor.IsStraight)
                {
                    var from = bends.Count > 0 ? bends[^1] : new(origin.Tip.X, origin.Tip.Y);
                    Guide(guides, end, Math.Abs(end.Y - from.Y) < 1e-8, Math.Abs(end.X - from.X) < 1e-8, path.Height);
                }
            }
            else ClearWirePreview();
            return true;
        }
        if (editor.SpatialDraft is { } draft && picking.Terminal(draft.Start) is { } a && picking.Terminal(draft.End) is { } b)
        {
            var valid = editor.SpatialTargetValid;
            if (!valid && held?.WireRoute is { } route && picking.UnprojectWire(screen, route.Height) is { } free)
            {
                if (editor.SpatialStart) a = (new(free.X, free.Y, b.Tip.Z), false);
                else if (editor.SpatialEnd) b = (new(free.X, free.Y, a.Tip.Z), false);
            }
            var oldRoute = held?.WireRoute;
            var path = valid && (editor.SpatialStart || editor.SpatialEnd)
                ? SceneWireClearance.Arrange(a.Tip, b.Tip, draft.ControlPoints, draft.IsStraight, style, a.IsSocket, b.IsSocket,
                    EarlierWireRoutes(project, draft.Id))
                : SceneWirePath.Build(a.Tip, b.Tip, draft.ControlPoints, draft.IsStraight, style, a.IsSocket, b.IsSocket,
                    oldRoute?.Lift ?? 0, oldRoute?.Departure ?? default, oldRoute?.Arrival ?? default);
            if (valid) committedPreview = path;
            ShowWire(path, valid ? SelectedWireInk : Rejected);
            foreach (var handle in path.Vertices) Marker(guides, handle, .85);
            if (editor.DragAlignment is { } alignment)
                Guide(guides, alignment.Point, alignment.Horizontal, alignment.Vertical, path.Height);
            return true;
        }
        if (editor.Selected is { } selected && owner.SceneNodes.TryGetValue(selected.Id, out var visual))
        {
            var path = replacedWire == selected.Id ? committedPreview : visual.Node.WireRoute;
            if (path is not null)
            {
                ShowWire(path, SelectedWireInk);
                foreach (var handle in path.Vertices) Marker(guides, handle, .85);
                return true;
            }
        }
        return false;
    }

    private IEnumerable<SceneWirePath> EarlierWireRoutes(ProjectViewModel project, Guid? current = null)
    {
        foreach (var wire in project.Model.Circuit.Wires)
        {
            if (wire.Id == current) yield break;
            if (owner.SceneNodes.TryGetValue(wire.Id, out var visual) && visual.Node.WireRoute is { } route)
                yield return route;
        }
    }

    private void ShowWire(SceneWirePath path, Color color)
    {
        var points = new List<ScenePoint>();
        Trace(points, path.Points);
        wirePreview.Color = color;
        wirePreview.Points = new(points.Select(SceneEditPicking.RenderPoint));
    }

    private void ClearWirePreview()
    {
        if (wirePreview.Points.Count > 0) wirePreview.Points = new Point3DCollection();
    }
}
