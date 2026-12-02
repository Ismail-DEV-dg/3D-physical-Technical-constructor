using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Wiring;

namespace CircuitEditor.App.ViewModels;

public sealed partial class WireEditorViewModel
{
    internal bool PickContact(WireEndpoint endpoint, LayoutPoint point)
    {
        if (!project.CanEdit || WireGeometry.Resolve(project.Model, endpoint) is null) return false;
        Pointer = point;
        if (first is { } start) return Connect(start, endpoint);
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

    internal bool BeginSpatialWireEdit(Guid id, int? vertex, LayoutPoint point)
    {
        if (!project.CanEdit || project.InGesture) return false;
        SelectForInspection(id);
        if (Selected is not { } wire) return false;
        if (vertex is { } index)
        {
            if ((uint)index >= (uint)Points(wire).Count) return false;
            BeginDrag(wire, index - 1);
        }
        else BeginBend(wire, point);
        return draggingNode is not null;
    }

    internal void UpdateSpatialWireEdit(LayoutPoint point, WireEndpoint? endpoint) => Drag(point, endpoint, spatial: true);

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
