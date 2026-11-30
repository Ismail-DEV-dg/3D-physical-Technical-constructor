using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Physical;

namespace CircuitEditor.Core.Wiring;

/// <summary>Подбирает прямоугольный изгиб с наименьшим числом пересечений деталей.</summary>
public static class WireGuide
{
    /// <summary>Возвращает рекомендуемый промежуточный узел, если концы не выровнены.</summary>
    public static LayoutPoint? Bend(CircuitProject project, WireEndpoint start, WireEndpoint? end,
        LayoutPoint a, LayoutPoint b)
    {
        const double clearance = .25;
        const double alignmentTolerance = 1e-8;
        if (Math.Abs(b.X - a.X) < alignmentTolerance || Math.Abs(b.Y - a.Y) < alignmentTolerance) return null;
        var horizontal = new LayoutPoint(b.X, a.Y);
        var vertical = new LayoutPoint(a.X, b.Y);
        var horizontalHits = 0;
        var verticalHits = 0;
        foreach (var item in project.Circuit.Components)
        {
            if (item.Id == start.OwnerId || item.Id == end?.OwnerId || project.FootprintFor(item) is not { } footprint)
                continue;
            var pose = project.MockupLayout.Get(item.Id);
            var local = ContactGeometry.Bounds(footprint, pose, PhysicalSettings.FreeGridMm);
            var bounds = local with { X = pose.X + local.X, Y = pose.Y + local.Y };
            if (Hits(a, horizontal, bounds) || Hits(horizontal, b, bounds)) horizontalHits++;
            if (Hits(a, vertical, bounds) || Hits(vertical, b, bounds)) verticalHits++;
        }
        return horizontalHits <= verticalHits ? horizontal : vertical;

        static bool Hits(LayoutPoint from, LayoutPoint to, LayoutRect bounds) =>
            bounds.Intersects(new(Math.Min(from.X, to.X) - clearance, Math.Min(from.Y, to.Y) - clearance,
                Math.Abs(from.X - to.X) + 2 * clearance, Math.Abs(from.Y - to.Y) + 2 * clearance));
    }
}
