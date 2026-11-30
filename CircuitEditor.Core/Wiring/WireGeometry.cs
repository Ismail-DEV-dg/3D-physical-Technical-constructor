using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Physical;
namespace CircuitEditor.Core.Wiring;
/// <summary>Разрешение физических концов и проверка перемычек без UI.</summary>
public static class WireGeometry
{
    /// <summary>Координаты конца; вычисляются заново, поэтому следуют за компонентом.</summary>
    public static LayoutPoint? Resolve(CircuitProject project, WireEndpoint endpoint)
    {
        if (endpoint.Kind == WireEndpointKind.BreadboardHole)
        {
            var board = project.Breadboards.FirstOrDefault(b => b.Id == endpoint.OwnerId);
            var hole = board?.Definition.Holes.FirstOrDefault(h => h.Id == endpoint.TerminalId);
            return board is not null && hole is not null ? Breadboards.BreadboardGeometry.World(board,hole.Position) : null;
        }
        var component = project.Circuit.Components.FirstOrDefault(c => c.Id == endpoint.OwnerId);
        var footprint = component is null ? null : project.FootprintFor(component);
        var contact = footprint?.Contacts.FirstOrDefault(c => c.Id == endpoint.TerminalId);
        return component is not null && footprint is not null && contact is not null
            ? ContactGeometry.World(footprint, contact, project.MockupLayout.Get(component.Id), PhysicalSettings.FreeGridMm) : null;
    }
    /// <summary>Возвращает штатную роль физического вывода компонента.</summary>
    public static PinType? PinRole(CircuitProject project, WireEndpoint endpoint)
    {
        if (endpoint.Kind != WireEndpointKind.ComponentContact) return null;
        var component = project.Circuit.Components.FirstOrDefault(item => item.Id == endpoint.OwnerId);
        if (component is null) return null;
        var footprint = project.FootprintFor(component);
        var pin = footprint?.Contacts.FirstOrDefault(contact => contact.Id == endpoint.TerminalId)?.ElectricalPinId;
        return component.Definition.Pins.FirstOrDefault(definition => definition.Id == pin)?.Type;
    }

    /// <summary>Атомарная проверка существования, длины и дубликатов.</summary>
    public static string? Validate(CircuitProject project, Wire wire) =>
        Validate(project, wire.Start, wire.End, wire.Id);

    /// <summary>Проверяет пару контактов до создания перемычки.</summary>
    public static string? Validate(CircuitProject project, WireEndpoint start, WireEndpoint end, Guid? existingId = null)
    {
        var a = Resolve(project, start); var b = Resolve(project, end);
        if (a is null || b is null) return "Конец должен находиться на физическом контакте или отверстии.";
        if (a == b) return "Нулевая длина перемычки недопустима.";
        if (project.Circuit.Wires.Any(w => w.Id != existingId &&
            (w.Start == start && w.End == end || w.Start == end && w.End == start)))
            return "Такое соединение уже существует.";
        return null;
    }
    /// <summary>Ближайшая допустимая точка в общем допуске привязки.</summary>
    public static WireEndpoint? Nearest(CircuitProject project, LayoutPoint point)
    {
        WireEndpoint? nearest = null; var distance = PhysicalSettings.HoleCaptureRadiusMm * PhysicalSettings.HoleCaptureRadiusMm;
        foreach (var component in project.Circuit.Components)
        {
            if (project.FootprintFor(component) is not { } footprint) continue;
            var pose = project.MockupLayout.Get(component.Id);
            foreach (var contact in footprint.Contacts)
                if (Closer(point, ContactGeometry.World(footprint, contact, pose, PhysicalSettings.FreeGridMm)))
                    nearest = WireEndpoint.Contact(component.Id, contact.Id);
        }
        foreach (var board in project.Breadboards)
        {
            var local = Breadboards.BreadboardGeometry.Local(board, point);
            foreach (var hole in board.Definition.Holes)
                if (Closer(local, hole.Position)) nearest = WireEndpoint.Hole(board.Id, hole.Id);
        }
        return nearest;

        bool Closer(LayoutPoint cursor, LayoutPoint candidate)
        {
            var dx = candidate.X - cursor.X;
            var dy = candidate.Y - cursor.Y;
            var squared = dx * dx + dy * dy;
            if (!(squared < distance)) return false;
            distance = squared;
            return true;
        }
    }
}
