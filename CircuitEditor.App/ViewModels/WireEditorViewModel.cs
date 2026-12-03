using System.Runtime.CompilerServices;
using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Wiring;
using CommunityToolkit.Mvvm.ComponentModel;
namespace CircuitEditor.App.ViewModels;
public sealed partial class WireEditorViewModel(ProjectViewModel project) : ObservableObject
{
    private const double PickRadiusMm = 1.3;
    private const double AlignmentCaptureMm = 1;
    private readonly ConditionalWeakTable<Wire, WirePath> paths = new();
    private WireEndpoint? first;
    private readonly List<LayoutPoint> draftNodes = [];
    private Guid? selectedId;
    private int? draggingNode;
    private Wire? original;
    private bool invalidEnd;
    private (Wire Wire, WireEndpoint Contact, int Index, LayoutPoint Position, LayoutPoint Press)? contactPress;
    [ObservableProperty] private bool isWiring;
    partial void OnIsWiringChanged(bool value)
    {
        if (value && !project.CanEdit) { IsWiring = false; return; }
        if(!value){Cancel();selectedId=null;HoveredId=null;Refresh();}
        project.InvalidatePresentation();
    }
    public void Exit(){IsWiring=false;Cancel();selectedId=null;Refresh();}
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EndpointSummary))]
    private Guid? hoveredId;
    [ObservableProperty] private LayoutPoint pointer;
    public Wire? Selected => selectedId is Guid id ? project.Model.Circuit.Wires.FirstOrDefault(w => w.Id == id) : null;
    internal Guid? MenuPreviewId { get; private set; }
    internal void PreviewMenuWire(Guid? id)
    {
        if (MenuPreviewId == id) return;
        MenuPreviewId = id;
        project.InvalidatePresentation();
    }
    public bool HasSelection => Selected is not null;
    public string? EndpointSummary
    {
        get
        {
            var wire = HoveredId is { } id
                ? project.Model.Circuit.Wires.FirstOrDefault(item => item.Id == id) ?? Selected
                : Selected;
            if (wire is null) return null;
            var sameBoard = wire.Start.Kind == WireEndpointKind.BreadboardHole
                && wire.End.Kind == WireEndpointKind.BreadboardHole && wire.Start.OwnerId == wire.End.OwnerId;
            var label = sameBoard ? "Провод на макетной плате" : "Провод";
            return $"{label}: {DescribeEndpoint(wire.Start, !sameBoard)} — {DescribeEndpoint(wire.End, !sameBoard)}";
        }
    }

    internal string DescribeWire(Wire wire) => $"{DescribeEndpoint(wire.Start)} — {DescribeEndpoint(wire.End)}";
    internal string DescribeEndpoint(WireEndpoint endpoint, bool includeBoard = true)
    {
        if (endpoint.Kind == WireEndpointKind.ComponentContact)
        {
            var component = project.Components.FirstOrDefault(item => item.Model.Id == endpoint.OwnerId);
            var contact = component?.Footprint.Contacts.FirstOrDefault(item => item.Id == endpoint.TerminalId);
            return component is null ? endpoint.TerminalId : $"{component.Reference} · " +
                (component.Model.SplitterOutputs is not null ? endpoint.TerminalId : contact?.ElectricalPinId ?? endpoint.TerminalId);
        }

        var parts = endpoint.TerminalId.Split('/');
        var board = includeBoard ? "Макетная плата · " : "";
        if (parts.Length == 3 && parts[0] is "left" or "right" && int.TryParse(parts[2], out var row))
            return $"{board}{parts[1]}{row}";
        if (parts.Length != 2 || !int.TryParse(parts[1], out var hole))
            return board + endpoint.TerminalId;
        var rail = parts[0] switch
        {
            "left-positive" => "левая +",
            "left-negative" => "левая −",
            "right-positive" => "правая +",
            "right-negative" => "правая −",
            _ => parts[0]
        };
        return $"Шина {rail} · {hole}";
    }
    public LayoutPoint? DraggedStart => draggingNode == -1 ? Pointer : null;
    public LayoutPoint? DraggedEnd => draggingNode is not null && Selected is { } w && draggingNode == w.ControlPoints.Count ? Pointer : null;
    public WireEndpoint? PreviewStart => first;
    internal IReadOnlyList<LayoutPoint> DraftNodes => straightForNewWires ? draftNodes : [];
    internal (LayoutPoint Point, bool Horizontal, bool Vertical)? DragAlignment { get; private set; }
    internal (LayoutPoint End, bool Horizontal, bool Vertical, bool Snapped, bool Allowed) Guide(LayoutPoint start)
    {
        var target = WireGeometry.Nearest(project.Model, Pointer);
        var anchor = draftNodes.Count == 0 ? start : draftNodes[^1];
        var end = target is null ? Align(anchor, Pointer) : WireGeometry.Resolve(project.Model, target) ?? Pointer;
        return (end, straightForNewWires && Math.Abs(end.Y - anchor.Y) < 1e-8,
            straightForNewWires && Math.Abs(end.X - anchor.X) < 1e-8,
            target is not null, target is null || first is null || WireGeometry.Validate(project.Model, first, target) is null);
    }

    private LayoutPoint Align(LayoutPoint anchor, LayoutPoint point)
    {
        if (!straightForNewWires) return point;
        var dx = Math.Abs(point.X - anchor.X);
        var dy = Math.Abs(point.Y - anchor.Y);
        if (dy <= AlignmentCaptureMm && dy <= dx) return point with { Y = anchor.Y };
        return dx <= AlignmentCaptureMm ? point with { X = anchor.X } : point;
    }
    private ColorPaletteViewModel? colorPicker;
    private Wire? GetWire(Guid? id) => id is not null ? project.Model.Circuit.Wires.FirstOrDefault(wire => wire.Id == id) : null;
    public ColorPaletteViewModel ColorPicker => colorPicker ??= new(() => color, value => Recolor(null, value));
    internal ColorPaletteViewModel ColorForWire(Guid id) => new(
        () => GetWire(id)?.Color ?? color, value => Recolor(id, value));
    private string color = WirePalette.Colors[0];
    public string Color
    {
        get => Selected?.Color ?? color;
        set => Recolor(selectedId, value);
    }
    private void Recolor(Guid? id, string value)
    {
        if (!project.CanEdit || !ComponentProperties.IsColor(value)) return;
        var wire = GetWire(id);
        if (id is not null && wire is null) return;
        value = value.ToUpperInvariant();
        if (id is null) color = value;
        if (wire is not null && wire.Color != value)
        {
            project.Model.Circuit.PutWire(new Wire(wire.Id, wire.Start, wire.End, value, wire.ControlPoints, wire.IsStraight));
            project.Refresh();
        }
        OnPropertyChanged(nameof(Color));
        colorPicker?.Refresh();
    }
    private bool straightForNewWires;
    public bool IsStraight
    {
        get => Selected?.IsStraight ?? straightForNewWires;
        set
        {
            if (!project.CanEdit) return;
            straightForNewWires = value;
            if (!value) draftNodes.Clear();
            if (Selected is { } wire && wire.IsStraight != value)
            {
                project.Model.Circuit.PutWire(new Wire(wire.Id, wire.Start, wire.End, wire.Color, wire.ControlPoints, value));
                project.Refresh();
            }
            OnPropertyChanged();
        }
    }
    public void SelectForInspection(Guid? id) { if (selectedId != id) { selectedId = id; Refresh(); } }
    internal bool SelectAt(LayoutPoint point)
    {
        var wire = Selected is { } selected && Hits(selected, point) ? selected : Hit(point);
        if (wire is null) return false;
        project.Select(null);
        SelectForInspection(wire.Id);
        return true;
    }
    public void Refresh() { OnPropertyChanged(nameof(Selected)); OnPropertyChanged(nameof(HasSelection)); OnPropertyChanged(nameof(EndpointSummary)); OnPropertyChanged(nameof(Color)); OnPropertyChanged(nameof(IsStraight)); colorPicker?.Refresh(); }
    public bool Handle(CanvasInput input, LayoutPoint point)
    {
        if (!project.CanEdit || input.Pan) return false;
        if (input.Action == CanvasAction.Cancel && (first is not null || draggingNode is not null))
        { Cancel(); return true; }
        if (input.Action == CanvasAction.Delete && Selected is { } deleted)
        {
            project.Model.Circuit.RemoveWire(deleted.Id); selectedId = null; project.Refresh(); Refresh(); return true;
        }
        if (contactPress is { } press && input.Action is CanvasAction.Move or CanvasAction.Up)
        {
            var moved = input.WindowPointer is null
                ? Distance(press.Position, point) >= .5 : input.ExceedsDragThreshold(press.Press);
            if (moved)
            {
                contactPress = null;
                BeginDrag(press.Wire, press.Index);
            }
            else if (input.Action == CanvasAction.Up)
            {
                contactPress = null;
                return PickContact(press.Contact, press.Position);
            }
            else return true;
        }
        if (input.Action == CanvasAction.Move)
        {
            if (draggingNode is not null && original is not null) { Drag(point); return true; }
            if (first is not null) { Pointer = point; return true; }
            var hover = Selected is { } active && Hits(active, point) ? active.Id : Hit(point)?.Id;
            if (hover != HoveredId) { HoveredId = hover; return true; }
            return false;
        }
        if (input.Action == CanvasAction.Up && draggingNode is not null)
        {
            Drag(point);
            FinishWireEdit();
            return true;
        }
        if (input.Action != CanvasAction.Down) return false;
        if (first is not null)
        {
            Pointer = point;
            var end = WireGeometry.Nearest(project.Model, point);
            if (end is null)
            {
                if (straightForNewWires && WireGeometry.Resolve(project.Model, first) is { } start)
                {
                    var anchor = draftNodes.Count == 0 ? start : draftNodes[^1];
                    var node = Align(anchor, point);
                    if (node != anchor) draftNodes.Add(node);
                }
                else project.StatusMessage = "Выберите контакт или отверстие; Esc — отмена.";
                return true;
            }
            Connect(first, end);
            return true;
        }
        if (IsWiring && WireGeometry.Nearest(project.Model, point) is { } contact)
        {
            if (Selected is { } wire && (contact == wire.Start || contact == wire.End))
            {
                contactPress = (wire, contact, contact == wire.Start ? -1 : wire.ControlPoints.Count, point, input.GesturePoint);
                return true;
            }
            return PickContact(contact, point);
        }
        if (Selected is { } selected)
        {
            var points = Points(selected);
            for (var i = 0; i < points.Count; i++)
                if (Distance(points[i], point) <= PickRadiusMm)
                { BeginDrag(selected, i - 1); return true; }
        }
        var hit = Selected is { } selectedWire && Hits(selectedWire, point) ? selectedWire : Hit(point);
        if (hit is not null)
        {
            var alreadySelected = selectedId == hit.Id;
            selectedId = hit.Id; project.Select(null); Refresh();
            if (alreadySelected)
            {
                BeginBend(hit, point);
            }
            return true;
        }
        selectedId = null; Refresh(); return false;
    }
    public void Cancel()
    { first = null; draftNodes.Clear(); contactPress = null; draggingNode = null; original = null; invalidEnd = false; ClearSpatialWireEdit(); project.CancelGesture(); Refresh(); }

    internal bool Connect(WireEndpoint start, WireEndpoint end, IReadOnlyList<LayoutPoint>? route = null)
    {
        if (!project.CanEdit || project.InGesture) return false;
        try
        {
            if (WireGeometry.Validate(project.Model, start, end) is { } error)
            {
                project.StatusMessage = error;
                return false;
            }
            var wire = new Wire(start, end, color, first == start && straightForNewWires ? route ?? draftNodes : [], straightForNewWires);
            var own = project.BeginGesture("Соединение выводов");
            if (first == start) { first = null; draftNodes.Clear(); }
            project.Model.Circuit.PutWire(wire);
            if (own) project.EndGesture();
            project.Select(null);
            SelectForInspection(wire.Id);
            project.StatusMessage = "Перемычка создана.";
            return true;
        }
        catch (ArgumentException error) { project.StatusMessage = error.Message; return false; }
    }
    private void BeginDrag(Wire wire, int index)
    { original = wire; draggingNode = index; Pointer = Points(wire)[index+1]; project.BeginGesture("Изменение перемычки"); }
    private void Drag(LayoutPoint point)
    {
        DragAlignment = null;
        Pointer = point;
        var wire = Selected; if (wire is null || original is null) return;
        var start = wire.Start; var end = wire.End; var nodes = wire.ControlPoints.ToArray();
        if (draggingNode == -1 || draggingNode == nodes.Length)
        {
            var endpoint = WireGeometry.Nearest(project.Model, point);
            invalidEnd = endpoint is null;
            if (endpoint is null) { Pointer = point; return; }
            if (draggingNode == -1) start = endpoint; else end = endpoint;
            if (start == end) { invalidEnd = true; project.StatusMessage = "Нулевая длина перемычки."; return; }
        }
        else
        {
            var index = draggingNode!.Value;
            if (wire.IsStraight)
            {
                var points = Points(wire);
                if (points.Count == nodes.Length + 2)
                    point = AlignBend(point, points[index], points[index + 2]);
            }
            nodes[index] = point;
        }
        try { project.Model.Circuit.PutWire(new Wire(wire.Id, start, end, wire.Color, nodes, wire.IsStraight)); project.Refresh(); }
        catch (ArgumentException e) { project.StatusMessage = e.Message; }
    }

    private LayoutPoint AlignBend(LayoutPoint point, LayoutPoint before, LayoutPoint after)
    {
        var x = ClosestAxis(point.X, before.X, after.X);
        var y = ClosestAxis(point.Y, before.Y, after.Y);
        var aligned = new LayoutPoint(x ?? point.X, y ?? point.Y);
        DragAlignment = (aligned, y.HasValue, x.HasValue);
        return aligned;
    }

    private static double? ClosestAxis(double value, double before, double after)
    {
        var closest = Math.Abs(value - before) <= Math.Abs(value - after) ? before : after;
        return Math.Abs(value - closest) <= AlignmentCaptureMm ? closest : null;
    }
    public IReadOnlyList<LayoutPoint> Points(Wire wire)
    {
        var a = WireGeometry.Resolve(project.Model, wire.Start); var b = WireGeometry.Resolve(project.Model, wire.End);
        return a is null || b is null ? [] : new[] { a.Value }.Concat(wire.ControlPoints).Append(b.Value).ToArray();
    }
    internal void InvalidatePaths() => paths.Clear();

    internal WirePath? GetPath(Wire wire)
    {
        if (paths.TryGetValue(wire, out var existing)) return existing;
        var terminals = Points(wire);
        if (terminals.Count < 2) return null;
        var path = new WirePath(terminals.ToArray(), wire.IsStraight);
        paths.Add(wire, path);
        return path;
    }

    internal IEnumerable<Wire> Hits(LayoutPoint point)
    {
        var wires = project.Model.Circuit.Wires;
        for (var i = wires.Count - 1; i >= 0; i--)
            if (Hits(wires[i], point)) yield return wires[i];
    }
    private Wire? Hit(LayoutPoint point) => Hits(point).FirstOrDefault();

    private bool Hits(Wire wire, LayoutPoint point)
    {
        if (GetPath(wire) is not { } path) return false;
        var b = path.Bounds;
        if (point.X < b.X - PickRadiusMm || point.X > b.Right + PickRadiusMm ||
            point.Y < b.Y - PickRadiusMm || point.Y > b.Bottom + PickRadiusMm) return false;
        for (var i = 1; i < path.Points.Count; i++)
            if (SegmentDistance(point, path.Points[i - 1], path.Points[i]) <= PickRadiusMm) return true;
        return false;
    }

    private static double SegmentDistance(LayoutPoint p, LayoutPoint a, LayoutPoint b)
    {
        var dx = b.X - a.X; var dy = b.Y - a.Y; var squared = dx * dx + dy * dy;
        var t = squared == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / squared, 0, 1);
        return Distance(p, new(a.X + t * dx, a.Y + t * dy));
    }
    private static double Distance(LayoutPoint a, LayoutPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
