using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using CircuitEditor.Core.Wiring;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed class ScenePinAdorner : Adorner
{
    private readonly PinHoverOverlay marker = new();

    internal ScenePinAdorner(SceneViewport viewport) : base(viewport)
    {
        IsHitTestVisible = false;
        AddVisualChild(marker);
    }

    protected override int VisualChildrenCount => 1;
    protected override Visual GetVisualChild(int index) => index == 0 ? marker : throw new ArgumentOutOfRangeException(nameof(index));

    internal void Show(WireEndpoint? endpoint, Point center = default) =>
        marker.Update(endpoint is null ? null : $"{endpoint.OwnerId}:{endpoint.TerminalId}", center, 5);
}
