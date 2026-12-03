using System.Collections.Immutable;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Wiring;

namespace CircuitEditor.Core.Scene;

/// <summary>Одна геометрия перемычки для предпросмотра, выбора и построения меша.</summary>
public sealed class SceneWirePath
{
    private SceneWirePath(ScenePoint start, ScenePoint end, IReadOnlyList<LayoutPoint> bends, bool straight,
        SceneWireProfile style, bool startSocket, bool endSocket)
    {
        var path = new List<ScenePoint>();
        var spans = new List<int>();
        var head = Mouth(start, startSocket);
        var to = Mouth(end, endSocket);
        Height = RoutingHeight(head, to, style);
        LayoutPoint[] plan = [new(start.X, start.Y), .. bends, new(end.X, end.Y)];
        Vertices = [head, .. bends.Select(p => new ScenePoint(p.X, p.Y, Height)), to];
        Add(start, 0);
        Add(head, 0);
        if (straight)
        {
            Add(head with { Z = Height }, 0);
            for (var i = 1; i < plan.Length; i++)
                Add(new(plan[i].X, plan[i].Y, Height), i - 1);
        }
        else
        {
            var samples = WireCurve.Sample(plan);
            const int steps = WireCurve.SegmentsPerSpan;
            var tailScale = bends.Count == 0 ? 2d : 1d;
            for (var i = 1; i < samples.Count - 1; i++)
            {
                var a = Math.Min(1, i * tailScale / steps);
                var b = Math.Min(1, (samples.Count - 1 - i) * tailScale / steps);
                var height = Height - (Height - head.Z) * EaseTail(a) - (Height - to.Z) * EaseTail(b);
                Add(new(samples[i].X, samples[i].Y, height), (i - 1) / steps);
            }
        }
        Add(to, bends.Count);
        Add(end, bends.Count);
        Points = [.. path];
        SpanIndices = [.. spans];

        void Add(ScenePoint point, int span)
        {
            if (path.Count > 0)
            {
                if (path[^1] == point) return;
                spans.Add(span);
            }
            path.Add(point);
        }
    }

    /// <summary>Путь от физического конца до конца, включая часть внутри гнезда.</summary>
    public ImmutableArray<ScenePoint> Points { get; }
    /// <summary>Ручки на видимых концах и в точных координатах управляющих узлов.</summary>
    public ImmutableArray<ScenePoint> Vertices { get; }
    /// <summary>Позиция вставки изгиба для каждого отрезка между соседними точками пути.</summary>
    public ImmutableArray<int> SpanIndices { get; }
    /// <summary>Высота управляющих точек, независимая от длины и положения изгибов.</summary>
    public double Height { get; }

    /// <summary>Строит путь с заданными концами и способом прокладки.</summary>
    public static SceneWirePath Build(ScenePoint start, ScenePoint end, IReadOnlyList<LayoutPoint> bends,
        bool straight, SceneWireProfile style, bool startSocket = false, bool endSocket = false) =>
        new(start, end, bends, straight, style, startSocket, endSocket);

    /// <summary>Возвращает видимую точку гнезда, подходящую для выбора мышью.</summary>
    public static ScenePoint Mouth(ScenePoint point, bool isSocket) =>
        isSocket ? point with { Z = point.Z + SceneContactDepth.Insertion } : point;

    /// <summary>Определяет высоту трассы по видимым концам.</summary>
    public static double RoutingHeight(ScenePoint head, ScenePoint to, SceneWireProfile style) =>
        Math.Max(head.Z, to.Z) + style.Rise;

    private static double EaseTail(double t) => 1 - t * t * (3 - 2 * t);
}
