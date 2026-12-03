using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Placement;

namespace CircuitEditor.App.ViewModels;

public sealed partial class BreadboardViewModel
{
    private LayoutRect ComponentBounds(ComponentViewModel item)
    {
        var pose = PlacementOf(item);
        var local = ContactGeometry.Bounds(item.Footprint, pose, Board?.Definition.HolePitch ?? PhysicalSettings.FreeGridMm);
        return new(pose.X + local.X, pose.Y + local.Y, local.Width, local.Height);
    }

    internal LayoutRect? SelectedComponentScreenBounds()
    {
        if (Project.SelectedComponent is not { } item) return null;
        var bounds = ComponentBounds(item);
        return new(OffsetX + PhysicalSettings.ToPixels(bounds.X) * Zoom,
            OffsetY + PhysicalSettings.ToPixels(bounds.Y) * Zoom,
            PhysicalSettings.ToPixels(bounds.Width) * Zoom, PhysicalSettings.ToPixels(bounds.Height) * Zoom);
    }

    internal (ColorPaletteViewModel? Colors, BoardInteractionViewModel? Board, bool ShowProperties) ContextAt(double x, double y)
    {
        if (Project.InGesture || IsPlacementArmed) return default;
        var point = new LayoutPoint(PhysicalSettings.ToMillimeters((x - OffsetX) / Zoom),
            PhysicalSettings.ToMillimeters((y - OffsetY) / Zoom));
        BoardInteraction.ClearSelection();
        if (Project.CanEdit && Project.Wiring.SelectAt(point) && Project.Wiring.Selected is { } wire)
            return (Project.Wiring.ColorForWire(wire.Id), null, true);
        var component = Project.Components.LastOrDefault(item => Hit(item, point.X, point.Y));
        if (component is not null && Project.IsComponentLocked(component))
        {
            if (Simulation?.HasSession != true) return default;
            Project.Select(component);
            return (null, null, Simulation.RuntimeInputs is not null);
        }
        if (component is not null)
        {
            Project.Select(component);
            return (component.ShowsColor ? Project.ColorForLed(component.Model.Id) : null, null, true);
        }
        if (!Project.CanEdit) return default;
        return BoardInteraction.SelectForMenu(point) ? (null, BoardInteraction, false) : default;
    }
}
