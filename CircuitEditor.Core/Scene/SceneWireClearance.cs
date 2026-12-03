using CircuitEditor.Core.Layout;

namespace CircuitEditor.Core.Scene;

/// <summary>Разводит близкие трассы в 3D с сохранением физических точек подключения.</summary>
public static class SceneWireClearance
{
    private const double ClearanceRadii = 2.35;
    private const double GeometryTolerance = 1e-8;
    private const double FanStepRadians = 2.399963229728653;

    /// <summary>Подбирает высоту новой трассы относительно уже выложенных перемычек.</summary>
    public static SceneWirePath Arrange(ScenePoint start, ScenePoint end, IReadOnlyList<LayoutPoint> bends, bool straight,
        SceneWireProfile style, bool startSocket, bool endSocket, IEnumerable<SceneWirePath> placed)
    {
        var baseline = SceneWirePath.Build(start, end, bends, straight, style, startSocket, endSocket);
        var spacing = style.Radius * ClearanceRadii;
        var heights = new List<double>();
        var startCount = 0;
        var endCount = 0;
        foreach (var route in placed)
        {
            if (AtTerminal(route, start)) startCount++;
            if (AtTerminal(route, end)) endCount++;
            if (Near(baseline.Bounds, route.Bounds, spacing) && NearPath(baseline, route, spacing))
                heights.Add(route.Height);
        }

        var height = baseline.Height;
        heights.Sort();
        foreach (var occupied in heights)
            if (Math.Abs(height - occupied) < spacing - GeometryTolerance) height = occupied + spacing;
        var lift = height - baseline.Height;
        if (lift == 0 && startCount == 0 && endCount == 0) return baseline;
        return SceneWirePath.Build(start, end, bends, straight, style, startSocket, endSocket, lift,
            Fan(startCount, spacing), Fan(endCount, spacing));
    }

    private static bool AtTerminal(SceneWirePath route, ScenePoint terminal) =>
        DistanceSquared(route.Points[0], terminal) < GeometryTolerance &&
            Math.Abs(route.Points[0].Z - terminal.Z) < GeometryTolerance ||
        DistanceSquared(route.Points[^1], terminal) < GeometryTolerance &&
            Math.Abs(route.Points[^1].Z - terminal.Z) < GeometryTolerance;

    private static LayoutPoint Fan(int count, double spacing)
    {
        if (count == 0) return default;
        var angle = count * FanStepRadians;
        var radius = spacing * Math.Sqrt(count);
        return new(Math.Cos(angle) * radius, Math.Sin(angle) * radius);
    }

    private static bool Near(SceneBounds a, SceneBounds b, double gap) =>
        a.Min.X <= b.Max.X + gap && b.Min.X <= a.Max.X + gap &&
        a.Min.Y <= b.Max.Y + gap && b.Min.Y <= a.Max.Y + gap;

    private static bool NearPath(SceneWirePath a, SceneWirePath b, double gap)
    {
        var squared = gap * gap;
        for (var i = 1; i < a.Points.Length; i++)
        for (var j = 1; j < b.Points.Length; j++)
        {
            var p = a.Points[i - 1];
            var q = a.Points[i];
            var r = b.Points[j - 1];
            var s = b.Points[j];
            if (Math.Min(p.X, q.X) > Math.Max(r.X, s.X) + gap || Math.Min(r.X, s.X) > Math.Max(p.X, q.X) + gap ||
                Math.Min(p.Y, q.Y) > Math.Max(r.Y, s.Y) + gap || Math.Min(r.Y, s.Y) > Math.Max(p.Y, q.Y) + gap) continue;
            if (Crosses(p, q, r, s) || PointSegment(p, r, s) < squared || PointSegment(q, r, s) < squared ||
                PointSegment(r, p, q) < squared || PointSegment(s, p, q) < squared) return true;
        }
        return false;
    }

    private static bool Crosses(ScenePoint a, ScenePoint b, ScenePoint c, ScenePoint d)
    {
        static double Area(ScenePoint p, ScenePoint q, ScenePoint r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
        return Area(a, b, c) * Area(a, b, d) < 0 && Area(c, d, a) * Area(c, d, b) < 0;
    }

    private static double PointSegment(ScenePoint point, ScenePoint a, ScenePoint b)
    {
        var x = b.X - a.X;
        var y = b.Y - a.Y;
        var length = x * x + y * y;
        if (length <= GeometryTolerance) return DistanceSquared(point, a);
        var projection = Math.Clamp(((point.X - a.X) * x + (point.Y - a.Y) * y) / length, 0, 1);
        return DistanceSquared(point, new(a.X + x * projection, a.Y + y * projection, 0));
    }

    private static double DistanceSquared(ScenePoint a, ScenePoint b) =>
        (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
}
