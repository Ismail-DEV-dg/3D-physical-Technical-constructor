using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Media3D;
using CircuitEditor.App.Interaction;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Breadboards;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Scene;
using CircuitEditor.Core.Wiring;
using HelixToolkit.Wpf;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed partial class SceneEditing
{
    private readonly SceneViewport owner;
    private readonly SceneEditPicking picking;
    private readonly LinesVisual3D preview = new() { Thickness = 2 };
    private Point pressed;
    private SceneNode? held;
    private ScenePoint anchor;
    private int? vertex;
    private bool moving;
    private bool routeClick;
    private bool toolClick;
    private double? notePlane;
    private const double DragThresholdSquared = 16;
    private const double PreviewLift = .6;

    internal SceneEditing(SceneViewport owner)
    {
        this.owner = owner;
        picking = new(owner);
        owner.Children.Add(preview);
        owner.Children.Add(notes);
    }

    internal bool Begin(Point point)
    {
        if (owner.Workspace is not { Project: { } project, Mockup: { } mockup } vm) return false;
        if (vm.Simulation?.Instruments is { IsPicking: true } instruments)
            return instruments.TryPickEndpoint(picking.ContactsAt(point).FirstOrDefault());
        if (mockup.IsNetInspectionActive)
        {
            mockup.InspectContact(picking.ContactsAt(point).FirstOrDefault());
            UpdatePreview(point);
            return true;
        }
        var editingNote = NotePlaneAt(point);
        if (mockup.IsPlacementArmed || mockup.IsRulerActive || mockup.IsNoteToolActive || editingNote.HasValue)
        {
            if (!mockup.IsPlacementArmed && !mockup.IsRulerActive)
                notePlane = editingNote ?? PlacementHeight(point) + PreviewLift;
            if (ToolPoint(point) is not { } position) { notePlane = null; return true; }
            toolClick = true;
            vm.Route(CanvasAction.Down, position, new(point.X, point.Y));
            owner.CaptureMouse();
            UpdatePreview(point);
            return true;
        }

        var editor = project.Wiring;
        pressed = point;
        if (editor.PreviewStart is not null)
        {
            routeClick = true;
            owner.CaptureMouse();
            return true;
        }

        var hits = vm.ShowWires ? picking.WiresAt(point) : [];
        var selected = editor.Selected;
        var wire = hits.FirstOrDefault(hit => hit.Node.Id == selected?.Id);
        if (vm.ShowWires && selected is not null && owner.SceneNodes.TryGetValue(selected.Id, out var visual))
        {
            var points = editor.Points(selected);
            var marker = points.Select((position, index) => (index, point: picking.RoutePoint(visual.Node, position)))
                .Where(candidate => (picking.Project(candidate.point) - point).LengthSquared <= DragThresholdSquared * 4)
                .OrderBy(candidate => (picking.Project(candidate.point) - point).LengthSquared)
                .Select(candidate => ((int? Index, ScenePoint Point))(candidate.index, candidate.point)).FirstOrDefault();
            if (marker.Index is not null)
            {
                vertex = marker.Index;
                wire = (visual.Node, marker.Point);
            }
        }
        if (wire.Node is null) wire = hits.FirstOrDefault();
        if (editor.IsWiring && (selected is null || wire.Node?.Id != selected.Id) && picking.ContactsAt(point).Count > 0)
        {
            routeClick = true;
            owner.CaptureMouse();
            return true;
        }
        var front = owner.Find(point);
        if (wire.Node is not null && (front is null || front.Layer == SceneLayer.Wire || wire.Node.Id == selected?.Id))
        {
            held = wire.Node;
            anchor = wire.OnPath;
        }
        else if (front is not null && !editor.IsWiring && vm.CanMove(front))
        {
            held = front;
            if (picking.Unproject(point, front.Pose.Origin.Z) is not { } world) { held = null; return false; }
            anchor = new(world.X, world.Y, front.Pose.Origin.Z);
            vm.SpatialRotation = 0;
        }
        if (held is null) return false;
        owner.CaptureMouse();
        return true;
    }

    internal bool Move(Point point, bool left)
    {
        if (owner.Workspace is not { Project: { } project, Mockup: { } mockup } vm) return false;
        if (left && held is { } node)
        {
            if (!moving && (pressed - point).LengthSquared >= DragThresholdSquared)
            {
                vm.Pick(node.Id, node.Layer);
                moving = node.Layer != SceneLayer.Wire ||
                    project.Wiring.BeginSpatialWireEdit(node.Id, vertex, new(anchor.X, anchor.Y));
            }
            if (moving && picking.Unproject(point, anchor.Z) is { } at)
            {
                if (node.Layer == SceneLayer.Wire)
                    project.Wiring.UpdateSpatialWireEdit(at, IsWireEnd(project.Wiring) ? picking.ContactsAt(point).FirstOrDefault() : null);
                UpdatePreview(point);
            }
            return true;
        }
        if (routeClick || toolClick || project.Wiring.PreviewStart is not null || mockup.IsPlacementArmed || mockup.IsRulerActive)
        {
            if ((toolClick || mockup.IsPlacementArmed || mockup.IsRulerActive) && ToolPoint(point) is { } world)
                vm.Route(CanvasAction.Move, world, new(point.X, point.Y));
            UpdatePreview(point);
            return true;
        }
        return false;
    }

    internal bool End(Point point)
    {
        if (owner.Workspace is not { Project: { } project, Mockup: { } mockup } vm) return false;
        if (!routeClick && !toolClick && held is null) return false;
        var node = held;
        var angle = vm.SpatialRotation ?? 0;
        var wasMoving = moving;
        var click = routeClick;
        var tool = toolClick;
        var reconnect = IsWireEnd(project.Wiring);
        var additive = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var toolPoint = tool ? ToolPoint(point) : null;
        ClearGesture();
        if (owner.IsMouseCaptured) owner.ReleaseMouseCapture();
        var world = picking.Unproject(point, anchor.Z);
        if (click)
        {
            if ((pressed - point).LengthSquared < DragThresholdSquared)
            {
                var contact = picking.ContactsAt(point).FirstOrDefault();
                if (contact is not null && picking.Anchor(contact) is { } target)
                    project.Wiring.PickContact(contact, new(target.X, target.Y));
                else if (PlacementPoint(point) is { } onBoard) project.Wiring.ExtendRoute(onBoard, addPoint: true);
            }
        }
        else if (toolPoint is { } at)
        {
            vm.Route(CanvasAction.Up, at, new(point.X, point.Y));
            if (mockup.IsEditingNote) OpenNoteEditor(vm);
        }
        else if (node is { } target)
        {
            if (wasMoving && target.Layer == SceneLayer.Wire)
            {
                if (world is { } drop) project.Wiring.UpdateSpatialWireEdit(drop,
                    reconnect ? picking.ContactsAt(point).FirstOrDefault() : null);
                project.Wiring.FinishWireEdit();
            }
            else if ((wasMoving || angle != 0) && world is { } drop)
                vm.MovePart(target, new(drop.X - anchor.X, drop.Y - anchor.Y), angle);
            else vm.Pick(target.Id, target.Layer, additive && target.Layer is SceneLayer.Component or SceneLayer.Board);
        }
        UpdatePreview(point);
        return true;
    }

    internal bool HasGesture => held is not null || routeClick || toolClick;

    internal void Cancel()
    {
        var vm = owner.Workspace;
        ClearGesture();
        if (owner.IsMouseCaptured) owner.ReleaseMouseCapture();
        vm?.Route(CanvasAction.Cancel);
        ClearPreview();
    }

    private void ClearGesture()
    {
        held = null;
        vertex = null;
        moving = routeClick = toolClick = false;
        notePlane = null;
        if (owner.Workspace is { } vm) vm.SpatialRotation = null;
    }

    private LayoutPoint? PlacementPoint(Point point)
    {
        return picking.Unproject(point, PlacementHeight(point)) ?? picking.Unproject(point);
    }

    private LayoutPoint? ToolPoint(Point screen) => notePlane is { } height
        ? picking.Unproject(screen, height) : PlacementPoint(screen);

    private double PlacementHeight(Point point)
    {
        if (owner.Workspace is not { ShowBreadboard: true, Mockup.Board: { } board } ||
            !owner.SceneNodes.TryGetValue(board.Id, out var visual)) return 0;
        var height = visual.Node.Profile.Clearance + visual.Node.Profile.Height;
        return picking.Unproject(point, height) is { } world && BreadboardGeometry.Contains(board, world) ? height : 0;
    }

    private static bool IsWireEnd(WireEditorViewModel editor) =>
        editor.DraggedStart is not null || editor.DraggedEnd is not null;
}
