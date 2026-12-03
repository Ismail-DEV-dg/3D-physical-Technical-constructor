using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Wiring;

namespace CircuitEditor.App.ViewModels;

public sealed partial class WireEditorViewModel
{
    private Wire? spatialDraft;
    private int? spatialVertex;
    private string? spatialError;
    private const double CoincidentAxisTolerance = 1e-4;

    internal Wire? SpatialDraft => spatialDraft;
    internal bool SpatialStart => spatialVertex == -1;
    internal bool SpatialEnd => spatialDraft is { } draft && spatialVertex == draft.ControlPoints.Count;
    internal bool SpatialTargetValid => spatialError is null;

    internal bool PickContact(WireEndpoint endpoint, LayoutPoint point, bool orthogonal = false)
    {
        if (!project.CanEdit || WireGeometry.Resolve(project.Model, endpoint) is null) return false;
        Pointer = point;
        if (first is { } start) return Connect(start, endpoint, orthogonal ? SpatialRouteTo(point) : null);
        IsWiring = true;
        SelectForInspection(null);
        project.Select(null);
        first = endpoint;
        project.StatusMessage = straightForNewWires
            ? "Щёлкните на холсте для изгиба или выберите конечный контакт."
            : "Выберите второй конец; Esc — отмена.";
        return true;
    }

    internal LayoutPoint? ExtendRoute(LayoutPoint point, bool addPoint)
    {
        if (first is not { } endpoint || WireGeometry.Resolve(project.Model, endpoint) is not { } start) return null;
        var anchor = draftNodes.Count == 0 ? start : draftNodes[^1];
        var aligned = Align(anchor, point);
        Pointer = point;
        if (addPoint && straightForNewWires && anchor != aligned) draftNodes.Add(aligned);
        return aligned;
    }

    internal IReadOnlyList<LayoutPoint> SpatialRouteTo(LayoutPoint end)
    {
        if (!straightForNewWires || first is not { } start || WireGeometry.Resolve(project.Model, start) is not { } origin)
            return DraftNodes;
        var last = draftNodes.Count == 0 ? origin : draftNodes[^1];
        var dx = end.X - last.X;
        var dy = end.Y - last.Y;
        if (Math.Abs(dx) <= CoincidentAxisTolerance || Math.Abs(dy) <= CoincidentAxisTolerance) return draftNodes;
        var corner = Math.Abs(dx) >= Math.Abs(dy) ? new LayoutPoint(end.X, last.Y) : new LayoutPoint(last.X, end.Y);
        return [.. draftNodes, corner];
    }

    internal bool BeginSpatialWireEdit(Guid id, int? vertex, LayoutPoint point, int? span = null)
    {
        if (!project.CanEdit || project.InGesture) return false;
        SelectForInspection(id);
        if (Selected is not { } wire) return false;
        var points = Points(wire);
        if (points.Count < 2 || vertex is { } index && (uint)index >= (uint)points.Count ||
            !project.BeginGesture("Изменение перемычки в 3D")) return false;
        var nodes = wire.ControlPoints.ToList();
        var position = vertex is { } handle ? handle - 1 :
            Math.Clamp(span ?? WireCurve.FindInsertionIndex(points, point, wire.IsStraight), 0, nodes.Count);
        if (vertex is null) nodes.Insert(position, point);
        spatialVertex = position;
        spatialDraft = new(wire.Id, wire.Start, wire.End, wire.Color, nodes, wire.IsStraight);
        spatialError = null;
        return true;
    }

    internal void UpdateSpatialWireEdit(LayoutPoint? point, WireEndpoint? endpoint)
    {
        if (spatialDraft is not { } wire || spatialVertex is not { } vertex) return;
        DragAlignment = null;
        if (SpatialStart || SpatialEnd)
        {
            var start = SpatialStart ? endpoint : wire.Start;
            var end = SpatialEnd ? endpoint : wire.End;
            spatialError = start is null || end is null ? "Перетащите конец на контакт или отверстие."
                : WireGeometry.Validate(project.Model, start, end, wire.Id);
            if (spatialError is null)
                spatialDraft = new(wire.Id, start!, end!, wire.Color, wire.ControlPoints, wire.IsStraight);
            return;
        }
        if (point is not { } at) return;
        var nodes = wire.ControlPoints.ToArray();
        var points = Points(wire);
        nodes[vertex] = wire.IsStraight && points.Count == nodes.Length + 2
            ? AlignBend(at, points[vertex], points[vertex + 2]) : at;
        spatialDraft = new(wire.Id, wire.Start, wire.End, wire.Color, nodes, wire.IsStraight);
    }

    internal bool FinishSpatialWireEdit()
    {
        if (spatialDraft is not { } draft) return false;
        var error = spatialError;
        ClearSpatialWireEdit();
        if (error is not null)
        {
            project.CancelGesture();
            project.StatusMessage = error;
            return false;
        }
        if (Selected is { } originalWire && draft.Start == originalWire.Start && draft.End == originalWire.End &&
            draft.ControlPoints.SequenceEqual(originalWire.ControlPoints))
        {
            project.EndGesture();
            return false;
        }
        project.Model.Circuit.PutWire(draft);
        project.EndGesture();
        project.Refresh();
        return true;
    }

    private void ClearSpatialWireEdit()
    {
        spatialDraft = null;
        spatialVertex = null;
        spatialError = null;
        DragAlignment = null;
    }

    internal void CancelSpatialWireDrag()
    {
        if (spatialDraft is null) return;
        ClearSpatialWireEdit();
        project.CancelGesture();
        project.Refresh();
    }

    internal void FinishWireEdit()
    {
        if (draggingNode is null) return;
        var error = invalidEnd ? "Конец должен находиться на контакте или отверстии."
            : Selected is { } wire ? WireGeometry.Validate(project.Model, wire) : "Перемычка удалена.";
        draggingNode = null; original = null; invalidEnd = false; DragAlignment = null;
        if (error is null) project.EndGesture();
        else { project.CancelGesture(); project.StatusMessage = error; }
        project.Refresh();
    }

    private void BeginBend(Wire wire, LayoutPoint point)
    {
        if (!project.BeginGesture("Изгиб перемычки")) return;
        original = wire;
        var nodes = wire.ControlPoints.ToList();
        draggingNode = WireCurve.FindInsertionIndex(Points(wire), point, wire.IsStraight);
        nodes.Insert(draggingNode.Value, point);
        project.Model.Circuit.PutWire(new Wire(wire.Id, wire.Start, wire.End, wire.Color, nodes, wire.IsStraight));
        project.Refresh();
    }
}
