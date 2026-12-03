using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Media3D;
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

    private double? NotePlaneAt(Point screen)
    {
        if (owner.Workspace?.Mockup is not { Project.CanEdit: true, Project.Wiring.IsWiring: false } mockup)
            return null;
        foreach (var note in mockup.Project.Model.MockupNotes.Reverse())
        {
            var height = AboveBoard(new(note.X, note.Y)).Z;
            if (picking.Unproject(screen, height) is { } p && ReferenceEquals(mockup.NoteAt(p), note)) return height;
        }
        return null;
    }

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
            .Select(note =>
            {
                var height = AboveBoard(new(note.X, note.Y)).Z;
                return (note, new ScenePoint(note.X + Math.Max(5, note.Text.Length * 1.45) / 2, note.Y + 1.5, height));
            }).ToArray();
        if (renderedNotes.SequenceEqual(current)) return;
        renderedNotes = current;
        notes.Children.Clear();
        foreach (var (note, origin) in current)
        {
            notes.Children.Add(new BillboardTextVisual3D
            {
                Position = SceneEditPicking.RenderPoint(origin),
                Text = note.Text, Foreground = Brushes.White, Background = Brushes.DarkSlateGray, FontSize = 14,
                Padding = new Thickness(3, 1, 3, 1)
            });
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
        if (mockup.PalettePreview is null && held is not { Layer: SceneLayer.Component or SceneLayer.Board or SceneLayer.Breadboard } &&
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
        else if (mockup.RulerStart is { } from && mockup.RulerEnd is { } to)
            Trace(lines, new[] { AboveBoard(from), AboveBoard(to) });
        Show(lines, ink);
    }

    private PalettePlacementPreview? HeldPreview(ThreeDViewModel vm, Point screen) =>
        (moving || vm.SpatialRotation is not null and not 0) && held is { Layer: SceneLayer.Component or SceneLayer.Board } part &&
        picking.Unproject(screen, anchor.Z) is { } at
            ? vm.PreviewMove(part, new(at.X - anchor.X, at.Y - anchor.Y)) : null;

    private ScenePoint AboveBoard(LayoutPoint point)
    {
        if (owner.Workspace is { ShowBreadboard: true, Mockup.Board: { } board } &&
            BreadboardGeometry.Contains(board, point) && owner.SceneNodes.TryGetValue(board.Id, out var visual))
            return new(point.X, point.Y, visual.Node.Profile.Clearance + visual.Node.Profile.Height + PreviewLift);
        return OnPlane(point);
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
