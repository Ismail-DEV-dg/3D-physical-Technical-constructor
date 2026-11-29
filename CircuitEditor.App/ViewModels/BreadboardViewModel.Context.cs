using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Physical;

namespace CircuitEditor.App.ViewModels;

public sealed partial class BreadboardViewModel
{
    internal (ColorPaletteViewModel? Colors, BoardInteractionViewModel? Board) ContextAt(double x, double y)
    {
        if (!Project.CanEdit || Project.InGesture || IsPlacementArmed) return default;
        var point = new LayoutPoint(PhysicalSettings.ToMillimeters((x - OffsetX) / Zoom),
            PhysicalSettings.ToMillimeters((y - OffsetY) / Zoom));
        BoardInteraction.ClearSelection();
        if (Project.Components.LastOrDefault(item => Hit(item, point.X, point.Y)) is { } component)
        {
            if (!component.ShowsColor) return default;
            Project.Select(component);
            return (Project.LedColorPicker, null);
        }
        if (Project.Wiring.SelectAt(point)) return (Project.Wiring.ColorPicker, null);
        return BoardInteraction.SelectForMenu(point) ? (null, BoardInteraction) : default;
    }
}
