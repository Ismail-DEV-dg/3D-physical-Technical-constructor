using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using CircuitEditor.App.Interaction;
using CircuitEditor.App.ViewModels;
using CircuitEditor.App.Views;
using CircuitEditor.Core.Breadboards;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Scene;
using CircuitEditor.Core.Wiring;
using HelixToolkit.Wpf;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed partial class SceneEditing
{
    private static readonly Color Accepted = Color.FromRgb(125, 241, 187);
    private static readonly Color Rejected = Color.FromRgb(255, 117, 128);
    private const double AnnotationLift = .055;
    private readonly ModelVisual3D notes = new();
    private (MockupNote Note, ScenePoint Origin)[] renderedNotes = [];
    private Popup? noteEditor;
    private Point lastPointer;

    internal void RefreshAdorners() => UpdatePreview(lastPointer);

    internal string? WithoutPreview(Func<string?> action, bool hideNotes)
    {
        owner.Children.Remove(preview);
        owner.Children.Remove(wirePreview);
        if (hideNotes) owner.Children.Remove(notes);
        try { return action(); }
        finally
        {
            owner.Children.Add(preview);
            owner.Children.Add(wirePreview);
            if (hideNotes) owner.Children.Add(notes);
        }
    }

    private (MockupNote Note, ScenePoint Position, NoteResizeHandle Handle)? PickNote(Point screen, bool includeHandles)
    {
        if (owner.Workspace?.Mockup is not { Project.CanEdit: true, Project.Wiring.IsWiring: false } mockup)
            return null;
        if (includeHandles && PickNoteHandle(screen) is { } handle) return handle;
        foreach (var note in mockup.Project.Model.MockupNotes.Reverse())
        {
            var displayed = mockup.DisplayNote(note);
            var origin = NotePosition(displayed);
            if (picking.UnprojectPlane(screen, origin.Z) is not { } point || !NoteDrawing.Contains(displayed, point))
                continue;
            if (!NoteOccluded(screen, point, origin.Z))
                return (note, new(point.X, point.Y, origin.Z), NoteResizeHandle.None);
        }
        return null;
    }

    internal (MockupNote Note, ScenePoint Position, NoteResizeHandle Handle)? PickNoteHandle(Point screen)
    {
        if (owner.Workspace?.Mockup is not { IsNoteModeHighlighted: false, IsRulerActive: false, SelectedNote: { } note })
            return null;
        var height = NotePosition(note).Z;
        var area = NoteDrawing.WorldBounds(note);
        var right = NoteDrawing.RightHandle(area);
        var edge = picking.Project(new(right.X, right.Y, height));
        var corner = picking.Project(new(area.Right, area.Bottom, height));
        var edgeDistance = (edge - screen).LengthSquared;
        var cornerDistance = (corner - screen).LengthSquared;
        const double handleRadiusSquared = 49;
        if (Math.Min(edgeDistance, cornerDistance) > handleRadiusSquared ||
            picking.UnprojectPlane(screen, height) is not { } at || NoteOccluded(screen, at, height)) return null;
        return (note, new(at.X, at.Y, height), cornerDistance <= edgeDistance ? NoteResizeHandle.Corner : NoteResizeHandle.Right);
    }

    private bool NoteOccluded(Point screen, LayoutPoint point, double height) =>
        owner.FindSurface(screen) is { } front && owner.Camera is ProjectionCamera camera &&
        Vector3D.DotProduct(front - new Point3D(point.X, -point.Y, height), camera.LookDirection) < 0;

    private void OpenNoteEditor(ThreeDViewModel vm)
    {
        if (noteEditor is { IsOpen: true } || vm.Mockup is not { } mockup) return;
        var editor = new SceneNoteEditorView { DataContext = mockup };
        var popup = new Popup
        {
            PlacementTarget = owner, Placement = PlacementMode.MousePoint,
            AllowsTransparency = true, StaysOpen = false, Child = editor
        };
        noteEditor = popup;
        BindingOperations.SetBinding(popup, Popup.IsOpenProperty,
            new Binding(nameof(BreadboardViewModel.IsEditingNote)) { Source = mockup, Mode = BindingMode.OneWay });
        popup.Closed += (_, _) =>
        {
            noteEditor = null;
            if (mockup.IsEditingNote) mockup.CancelNoteCommand.Execute(null);
            RefreshNotes();
        };
    }

    internal void RefreshNotes()
    {
        if (owner.Workspace?.Mockup is not { } mockup) return;
        var current = mockup.Project.Model.MockupNotes.Select(mockup.DisplayNote)
            .Select(note => (note, NotePosition(note))).ToArray();
        if (renderedNotes.SequenceEqual(current)) return;
        renderedNotes = current;
        while (notes.Children.Count > current.Length) notes.Children.RemoveAt(notes.Children.Count - 1);
        for (var index = 0; index < current.Length; index++)
        {
            if (index == notes.Children.Count) notes.Children.Add(new SceneNoteVisual());
            var (note, origin) = current[index];
            ((SceneNoteVisual)notes.Children[index]).Update(note, origin);
        }
    }

    internal void ClearPreview()
    {
        if (preview.Points.Count > 0) preview.Points = new Point3DCollection();
        ClearWirePreview();
    }

    private void UpdatePreview(Point screen)
    {
        if (owner.Workspace is not { Mockup: { } mockup } vm) return;
        lastPointer = screen;
        RefreshNotes();
        var lines = new List<ScenePoint>();
        var ink = Accepted;
        if (!mockup.IsRulerActive && !mockup.IsNoteModeHighlighted && !mockup.IsNetInspectionActive &&
            mockup.PalettePreview is null && held is not { Layer: SceneLayer.Component or SceneLayer.Board or SceneLayer.Breadboard } &&
            DrawWirePreview(vm, screen, lines))
        {
            Show(lines, ink);
            return;
        }
        ClearWirePreview();
        if ((mockup.PalettePreview ?? HeldPreview(vm, screen)) is { } part)
        {
            var pose = part.Pose;
            var body = ContactGeometry.Body(part.Footprint, pose, mockup.Board?.Definition.HolePitch ?? PhysicalSettings.FreeGridMm);
            var angle = pose.Rotation * Math.PI / 180;
            ScenePoint Corner(double x, double y) => new(pose.X + x * Math.Cos(angle) - y * Math.Sin(angle),
                pose.Y + x * Math.Sin(angle) + y * Math.Cos(angle), PlacementHeight(screen) + PreviewLift);
            Trace(lines, new[] { Corner(body.X, body.Y), Corner(body.Right, body.Y), Corner(body.Right, body.Bottom),
                Corner(body.X, body.Bottom), Corner(body.X, body.Y) });
            if (part.Insertion is { Success: false }) ink = Rejected;
            if (mockup.Board is { } board && part.Insertion is { Success: true } insertion)
                foreach (var pin in insertion.Bindings)
                    if (picking.Anchor(WireEndpoint.Hole(board.Id, pin.HoleId)) is { } hole) Marker(lines, hole, .8);
        }
        else if (mockup.BoardPreview is { } boardPreview)
        {
            var size = boardPreview.Definition;
            Trace(lines, new[] { new LayoutPoint(), new(size.Width, 0), new(size.Width, size.Height),
                new(0, size.Height), new() }.Select(p => OnPlane(BreadboardGeometry.World(boardPreview, p))));
        }
        else if (moving && held is { } movingPart && picking.Unproject(screen, anchor.Z) is { } at)
        {
            var old = movingPart.Bounds;
            var x = at.X - anchor.X;
            var y = at.Y - anchor.Y;
            var z = old.Max.Z + PreviewLift;
            Trace(lines, new[] { new ScenePoint(old.Min.X+x, old.Min.Y+y, z), new(old.Max.X+x, old.Min.Y+y, z),
                new(old.Max.X+x, old.Max.Y+y, z), new(old.Min.X+x, old.Max.Y+y, z), new(old.Min.X+x, old.Min.Y+y, z) });
        }
        else if (mockup.InspectedNet is { } net)
        {
            foreach (var terminal in net.Terminals)
            {
                var contact = terminal.Kind switch
                {
                    "h" => WireEndpoint.Hole(terminal.OwnerId, terminal.TerminalId),
                    "c" => WireEndpoint.Contact(terminal.OwnerId, terminal.TerminalId),
                    _ => null
                };
                if (contact is not null && picking.Anchor(contact) is { } point) Marker(lines, point, .95);
            }
        }
        else if (mockup.IsRulerActive && mockup.RulerStart is { } from && mockup.RulerEnd is { } to && rulerPlane is double height)
        {
            var start = new ScenePoint(from.X, from.Y, height);
            var end = new ScenePoint(to.X, to.Y, height);
            Trace(lines, [start, end]);
            Marker(lines, start, .75);
            if (from != to) Marker(lines, end, .75);
        }
        else if (mockup.SelectedNote is { } selected && !mockup.IsNoteModeHighlighted)
        {
            var note = mockup.DisplayNote(selected);
            var box = NoteDrawing.WorldBounds(note);
            var origin = NotePosition(note);
            var top = origin.Z + .02;
            Trace(lines, [new(box.Left, box.Top, top), new(box.Right, box.Top, top),
                new(box.Right, box.Bottom, top), new(box.Left, box.Bottom, top), new(box.Left, box.Top, top)]);
            var edge = NoteDrawing.RightHandle(box);
            DrawNoteHandle(lines, edge, top);
            DrawNoteHandle(lines, box.BottomRight, top);
        }
        Show(lines, ink);
    }

    private static void DrawNoteHandle(List<ScenePoint> lines, Point at, double z)
    {
        const double radius = .48;
        Trace(lines, [new(at.X-radius, at.Y-radius, z), new(at.X+radius, at.Y-radius, z),
            new(at.X+radius, at.Y+radius, z), new(at.X-radius, at.Y+radius, z), new(at.X-radius, at.Y-radius, z)]);
    }

    private PalettePlacementPreview? HeldPreview(ThreeDViewModel vm, Point screen) =>
        (moving || vm.SpatialRotation is not null and not 0) && held is { Layer: SceneLayer.Component or SceneLayer.Board } part &&
        picking.Unproject(screen, anchor.Z) is { } at
            ? vm.PreviewMove(part, new(at.X - anchor.X, at.Y - anchor.Y)) : null;

    private ScenePoint NotePosition(MockupNote note)
    {
        var point = new LayoutPoint(note.X, note.Y);
        var lift = owner.Workspace is { Mockup.Board: { } board } && BreadboardGeometry.Contains(board, point)
            ? BoardSurfaceHeight : 0;
        return new(note.X, note.Y, lift + AnnotationLift);
    }

    private static ScenePoint OnPlane(LayoutPoint point) => new(point.X, point.Y, PreviewLift);

    private static void Guide(List<ScenePoint> lines, LayoutPoint point, bool horizontal, bool vertical, double top)
    {
        const int reach = 18;
        const int interval = 3;
        const double dash = 1.1;
        for (var offset = -reach; offset < reach; offset += interval)
        {
            if (horizontal) lines.AddRange([new(point.X + offset, point.Y, top), new(point.X + offset + dash, point.Y, top)]);
            if (vertical) lines.AddRange([new(point.X, point.Y + offset, top), new(point.X, point.Y + offset + dash, top)]);
        }
    }

    private static void Marker(List<ScenePoint> lines, ScenePoint center, double radius)
    {
        var z = center.Z + PreviewLift;
        lines.AddRange([new(center.X-radius, center.Y, z), new(center.X+radius, center.Y, z),
            new(center.X, center.Y-radius, z), new(center.X, center.Y+radius, z)]);
    }

    private static void Trace(List<ScenePoint> lines, IEnumerable<ScenePoint> path)
    {
        using var points = path.GetEnumerator();
        if (!points.MoveNext()) return;
        var previous = points.Current;
        while (points.MoveNext())
        {
            lines.Add(previous);
            lines.Add(points.Current);
            previous = points.Current;
        }
    }

    private void Show(List<ScenePoint> lines, Color ink)
    {
        preview.Color = ink;
        preview.Points = new(lines.Select(SceneEditPicking.RenderPoint));
    }
}
