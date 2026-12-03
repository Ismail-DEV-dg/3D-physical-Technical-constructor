using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Threading;
using CircuitEditor.Core.Scene;
using CircuitEditor.Core.Wiring;
using CircuitEditor.App.Interaction;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed class SceneHover
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(100);
    private readonly SceneViewport target;
    private readonly ToolTip tip;
    private readonly DispatcherTimer timer;
    private readonly Func<Point, (WireEndpoint Endpoint, Point Center, string Summary, string Tip)?> contactAt;
    private readonly Func<Point, SceneNode?> find;
    private readonly Func<SceneNode?, string?> detail;
    private readonly Func<Point, SceneNode?, string?> status;
    private ScenePinAdorner? adorner;
    private AdornerLayer? layer;
    private Point? pending;

    public SceneHover(SceneViewport target, Func<Point, (WireEndpoint Endpoint, Point Center, string Summary, string Tip)?> contactAt,
        Func<Point, SceneNode?> find, Func<SceneNode?, string?> detail,
        Func<Point, SceneNode?, string?> status)
    {
        this.target = target;
        this.contactAt = contactAt;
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
        if (point is { } next && pending is { } previous && (next - previous).LengthSquared < 1) return;
        pending = point;
        timer.Stop();
        adorner?.Show(null);
        tip.IsOpen = false;
        if (point.HasValue) timer.Start();
        else StatusHints.Report(target, null);
    }

    internal void Detach()
    {
        Observe(null);
        if (adorner is not null) layer?.Remove(adorner);
        adorner = null;
        layer = null;
    }

    private void OnDelay(object? sender, EventArgs args)
    {
        timer.Stop();
        if (pending is not { } point || !target.IsMouseOver) return;
        if (contactAt(point) is { } contact)
        {
            if (adorner is null && AdornerLayer.GetAdornerLayer(target) is { } host)
            {
                layer = host;
                adorner = new ScenePinAdorner(target);
                layer.Add(adorner);
            }
            adorner?.Show(contact.Endpoint, contact.Center);
            StatusHints.Report(target, contact.Summary);
            tip.Content = contact.Tip;
            tip.IsOpen = true;
            return;
        }
        var hit = find(point);
        var title = detail(hit);
        if (title is null && hit is { } node)
            title = string.Join(" · ", new[] { node.Label, node.Name, node.Value }.Where(value => !string.IsNullOrWhiteSpace(value)));
        StatusHints.Report(target, status(point, hit) ?? title ??
            "3D · ПКМ с движением вращает камеру, две кнопки сдвигают её, колесо приближает к курсору.");
        if (string.IsNullOrWhiteSpace(title)) return;
        tip.Content = title;
        tip.IsOpen = true;
    }
}
