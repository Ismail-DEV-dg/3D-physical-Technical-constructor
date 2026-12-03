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
    private int grabbedSpan;
    private Vector wireGrabOffset;
    private bool moving;
    private bool routeClick;
    private bool toolClick;
    private bool placementClick;
    private double? notePlane;
    private double? rulerPlane;
    private const double DragThresholdSquared = 16;
    private const double PreviewLift = .6;

    internal SceneEditing(SceneViewport owner)
    {
        this.owner = owner;
        picking = new(owner);
        owner.Children.Add(preview);
        owner.Children.Add(wirePreview);
        owner.Children.Add(notes);
    }

    internal bool Begin(Point point, bool doubleClick = false)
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
        var editingNote = !mockup.IsPlacementArmed && !mockup.IsRulerActive ? PickNote(point, includeHandles: true) : null;
        if (mockup.IsPlacementArmed || mockup.IsRulerActive || mockup.IsNoteToolActive || editingNote is not null)
        {
            if (!mockup.IsPlacementArmed && !mockup.IsRulerActive)
                notePlane = editingNote?.Position.Z ?? PlacementHeight(point) + AnnotationLift;
            if (mockup.IsRulerActive && !mockup.IsRulerMeasuring)
                rulerPlane = BoardSurfaceHeight + PreviewLift;
            if (ToolPoint(point) is not { } position)
            {
                notePlane = null;
                if (mockup.IsRulerActive) project.StatusMessage = "Для измерения наклоните камеру или выберите «Сверху».";
                return true;
            }
            toolClick = true;
            placementClick = mockup.IsPlacementArmed;
            if (!placementClick)
                vm.Route(CanvasAction.Down, position, new(point.X, point.Y), noteTarget: editingNote?.Note,
                    noteHandle: editingNote?.Handle ?? NoteResizeHandle.None, doubleClick: doubleClick);
            owner.CaptureMouse();
            UpdatePreview(point);
            return true;
        }

        if (mockup.SelectedNote is not null)
        {
            mockup.SelectNote(null);
            UpdatePreview(point);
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
            var points = visual.Node.WireRoute?.Vertices ?? [];
            var marker = points.Select((position, index) => (index, point: position))
                .Where(candidate => (picking.Project(candidate.point) - point).LengthSquared <= DragThresholdSquared * 4)
                .OrderBy(candidate => (picking.Project(candidate.point) - point).LengthSquared)
                .Select(candidate => ((int? Index, ScenePoint Point))(candidate.index, candidate.point)).FirstOrDefault();
            if (marker.Index is not null)
            {
                vertex = marker.Index;
                wire = (visual.Node, marker.Point, 0);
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
            grabbedSpan = wire.Span;
            wireGrabOffset = point - picking.Project(anchor);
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
                if (node.Layer == SceneLayer.Wire && !IsTerminalVertex(node) && WireDragPoint(node, point) is null)
                {
                    project.StatusMessage = "Для изгиба провода поверните камеру или выберите «Сверху».";
                    return true;
                }
                vm.Pick(node.Id, node.Layer);
                moving = node.Layer != SceneLayer.Wire ||
                    project.Wiring.BeginSpatialWireEdit(node.Id, vertex, new(anchor.X, anchor.Y), grabbedSpan);
                if (moving && node.Layer == SceneLayer.Wire) ReplaceWire(node.Id);
            }
            if (moving)
            {
                if (node.Layer == SceneLayer.Wire)
                    UpdateWireDrag(project.Wiring, node, point);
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
        var samePress = (pressed - point).LengthSquared < DragThresholdSquared;
        var additive = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var toolPoint = tool ? ToolPoint(point) : null;
        if (click)
        {
            if (samePress) PlaceWirePoint(project, point);
        }
        else if (toolPoint is { } at)
        {
            if (placementClick) vm.Route(CanvasAction.Down, at, new(point.X, point.Y));
            vm.Route(CanvasAction.Up, at, new(point.X, point.Y));
        }
        else if (node is { } target)
        {
            if (wasMoving && target.Layer == SceneLayer.Wire)
            {
                UpdateWireDrag(project.Wiring, target, point);
                UpdatePreview(point);
                if (!project.Wiring.FinishSpatialWireEdit()) ReplaceWire(null);
            }
            else if ((wasMoving || angle != 0) && picking.Unproject(point, anchor.Z) is { } drop)
                vm.MovePart(target, new(drop.X - anchor.X, drop.Y - anchor.Y), angle);
            else if (samePress) vm.Pick(target.Id, target.Layer, additive && target.Layer is SceneLayer.Component or SceneLayer.Board);
        }
        ClearGesture();
        if (owner.IsMouseCaptured) owner.ReleaseMouseCapture();
        if (mockup.IsEditingNote) OpenNoteEditor(vm);
        UpdatePreview(point);
        return true;
    }

    internal bool HasGesture => held is not null || routeClick || toolClick;

    internal void InterruptForNavigation()
    {
        var vm = owner.Workspace;
        if (moving && held is { Layer: SceneLayer.Wire })
        {
            vm?.Project?.Wiring.CancelSpatialWireDrag();
            ReplaceWire(null);
        }
        else if (toolClick && !placementClick)
            vm?.Route(CanvasAction.Cancel);
        ClearGesture();
        ClearPreview();
        RefreshNotes();
    }

    internal void Cancel()
    {
        var vm = owner.Workspace;
        ClearGesture();
        if (owner.IsMouseCaptured) owner.ReleaseMouseCapture();
        vm?.Route(CanvasAction.Cancel);
        ReplaceWire(null);
        ClearPreview();
        RefreshNotes();
    }

    private void ClearGesture()
    {
        held = null;
        vertex = null;
        moving = routeClick = toolClick = placementClick = false;
        notePlane = null;
        if (owner.Workspace is { } vm) vm.SpatialRotation = null;
    }

    private LayoutPoint? PlacementPoint(Point point)
    {
        return picking.Unproject(point, PlacementHeight(point)) ?? picking.Unproject(point);
    }

    private LayoutPoint? ToolPoint(Point screen)
    {
        if (owner.Workspace?.Mockup?.IsRulerActive == true)
            return picking.UnprojectPlane(screen, rulerPlane ??= BoardSurfaceHeight + PreviewLift);
        return notePlane is { } height ? picking.UnprojectPlane(screen, height) : PlacementPoint(screen);
    }

    private double PlacementHeight(Point point)
    {
        if (owner.Workspace?.Mockup?.Board is not { } board) return 0;
        var height = BoardSurfaceHeight;
        return picking.Unproject(point, height) is { } world && BreadboardGeometry.Contains(board, world) ? height : 0;
    }

    private double BoardSurfaceHeight => owner.Workspace is { ShowBreadboard: true, Mockup.Board: { } board } &&
        owner.SceneNodes.TryGetValue(board.Id, out var visual) ? visual.Node.Profile.Clearance + visual.Node.Profile.Height : 0;

}
