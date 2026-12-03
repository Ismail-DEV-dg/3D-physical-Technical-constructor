using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using CircuitEditor.Core.Scene;
using CircuitEditor.App.Interaction;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed class SceneHover
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(300);
    private readonly FrameworkElement target;
    private readonly ToolTip tip;
    private readonly DispatcherTimer timer;
    private readonly Func<Point, SceneNode?> find;
    private readonly Func<Point, string?>? detail;
    private readonly Func<Point, SceneNode?, string?> status;
    private Point? pending;

    public SceneHover(FrameworkElement target, Func<Point, SceneNode?> find, Func<Point, string?> detail,
        Func<Point, SceneNode?, string?> status)
    {
        this.target = target;
        this.find = find;
        this.detail = detail;
        this.status = status;
        tip = new ToolTip { PlacementTarget = target, Placement = PlacementMode.Mouse, IsHitTestVisible = false };
        timer = new DispatcherTimer(DispatcherPriority.Background, target.Dispatcher) { Interval = Delay };
        timer.Tick += OnDelay;
    }

    public void Observe(Point? point)
    {
        if (pending == point) return;
        pending = point;
        timer.Stop();
        tip.IsOpen = false;
        if (point.HasValue) timer.Start();
        else StatusHints.Report(target, null);
    }

    private void OnDelay(object? sender, EventArgs args)
    {
        timer.Stop();
        if (pending is not { } point || !target.IsMouseOver) return;
        var hit = find(point);
        var title = detail?.Invoke(point);
        if (title is null && hit is { } node)
            title = string.Join(" · ", new[] { node.Label, node.Name, node.Value }.Where(value => !string.IsNullOrWhiteSpace(value)));
        StatusHints.Report(target, status(point, hit) ?? title ??
            "3D · ПКМ с движением вращает камеру, две кнопки сдвигают её, колесо приближает к курсору.");
        if (string.IsNullOrWhiteSpace(title)) return;
        tip.Content = title;
        tip.IsOpen = true;
    }
}
