using System.Collections.Immutable;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Wiring;

namespace CircuitEditor.Core.Scene;

/// <summary>Одна геометрия перемычки для предпросмотра, выбора и построения меша.</summary>
public sealed class SceneWirePath
{
    private SceneWirePath(ScenePoint start, ScenePoint end, IReadOnlyList<LayoutPoint> bends, bool straight,
        SceneWireProfile style, bool startSocket, bool endSocket, double lift, LayoutPoint departure, LayoutPoint arrival)
    {
        var path = new List<ScenePoint>();
        var spans = new List<int>();
        var head = Mouth(start, startSocket);
        var to = Mouth(end, endSocket);
        Lift = lift;
        Departure = departure;
        Arrival = arrival;
        Height = RoutingHeight(head, to, style) + lift;
        LayoutPoint[] plan = [new(start.X, start.Y), .. bends, new(end.X, end.Y)];
        Vertices = [head, .. bends.Select(p => new ScenePoint(p.X, p.Y, Height)), to];
        Add(start, 0);
        Add(head, 0);
        if (straight)
        {
            AddFan(head, departure, 0, entering: false);
            Add(head with { Z = Height }, 0);
            for (var i = 1; i < plan.Length; i++)
                Add(new(plan[i].X, plan[i].Y, Height), i - 1);
            AddFan(to, arrival, bends.Count, entering: true);
        }
        else
        {
            var samples = WireCurve.Sample(plan);
            const int steps = WireCurve.SegmentsPerSpan;
            var tailScale = bends.Count == 0 ? 2d : 1d;
            var transition = Math.Max(6 * style.Radius, 2 * style.Rise);
            for (var i = 1; i < samples.Count - 1; i++)
            {
                var a = Math.Min(1, i * tailScale / steps);
                var b = Math.Min(1, (samples.Count - 1 - i) * tailScale / steps);
                var height = Height - (Height - head.Z) * EaseTail(TailProgress(a, head, samples[i], transition))
                    - (Height - to.Z) * EaseTail(TailProgress(b, to, samples[i], transition));
                var spreadStart = FanWeight(a);
                var spreadEnd = FanWeight(b);
                Add(new(samples[i].X + departure.X * spreadStart + arrival.X * spreadEnd,
                    samples[i].Y + departure.Y * spreadStart + arrival.Y * spreadEnd, height), (i - 1) / steps);
            }
        }
        Add(to, bends.Count);
        Add(end, bends.Count);
        Points = [.. path];
        SpanIndices = [.. spans];
        Bounds = SceneBounds.From(Points);

        void AddFan(ScenePoint mouth, LayoutPoint offset, int span, bool entering)
        {
            if (offset == default) return;
            var high = new ScenePoint(mouth.X + offset.X, mouth.Y + offset.Y, Height);
            var low = high with { Z = mouth.Z + style.Radius };
            Add(entering ? high : low, span);
            Add(entering ? low : high, span);
        }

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
    /// <summary>Дополнительная высота, назначенная для разведения соседних перемычек.</summary>
    public double Lift { get; }
    /// <summary>Смещение изоляции рядом с общим начальным контактом.</summary>
    public LayoutPoint Departure { get; }
    /// <summary>Смещение изоляции рядом с общим конечным контактом.</summary>
    public LayoutPoint Arrival { get; }
    /// <summary>Габариты трассы без толщины изоляции.</summary>
    public SceneBounds Bounds { get; }

    /// <summary>Строит путь с заданными концами и способом прокладки.</summary>
    public static SceneWirePath Build(ScenePoint start, ScenePoint end, IReadOnlyList<LayoutPoint> bends,
        bool straight, SceneWireProfile style, bool startSocket = false, bool endSocket = false, double lift = 0,
        LayoutPoint departure = default, LayoutPoint arrival = default) =>
        new(start, end, bends, straight, style, startSocket, endSocket, lift, departure, arrival);

    /// <summary>Возвращает видимую точку гнезда, подходящую для выбора мышью.</summary>
    public static ScenePoint Mouth(ScenePoint point, bool isSocket) =>
        isSocket ? point with { Z = point.Z + SceneContactDepth.Insertion } : point;

    /// <summary>Определяет высоту трассы по видимым концам.</summary>
    public static double RoutingHeight(ScenePoint head, ScenePoint to, SceneWireProfile style) =>
        Math.Max(head.Z, to.Z) + style.Rise;

    private static double EaseTail(double t) => 1 - t * t * (3 - 2 * t);
    private static double FanWeight(double t) => Math.Min(1, t * 8) * EaseTail(Math.Min(1, t * 2));

    private static double TailProgress(double fraction, ScenePoint mouth, LayoutPoint sample, double transition)
    {
        if (fraction >= 1) return 1;
        var x = sample.X - mouth.X;
        var y = sample.Y - mouth.Y;
        return Math.Min(1, Math.Max(fraction, Math.Sqrt(x * x + y * y) / transition));
    }
}
