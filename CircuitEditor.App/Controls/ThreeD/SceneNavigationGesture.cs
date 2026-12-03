using System.Windows;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed class SceneNavigationGesture
{
    private const double DragThresholdSquared = 16;
    private Point origin;
    private Point previous;
    private bool moved;
    private bool usedPan;

    internal bool Active { get; private set; }
    internal bool Panning { get; private set; }

    internal void Begin(Point point, bool bothButtons)
    {
        Active = true;
        moved = usedPan = false;
        origin = previous = point;
        SetPan(bothButtons, point);
    }

    internal void SetPan(bool value, Point point)
    {
        if (value == Panning) return;
        Panning = value;
        usedPan |= value;
        previous = point;
    }

    internal Vector Move(Point point)
    {
        if (!moved && !usedPan && (point - origin).LengthSquared < DragThresholdSquared) return default;
        moved = true;
        var delta = point - previous;
        previous = point;
        return delta;
    }

    internal bool End(Point point)
    {
        var menu = Active && !moved && !usedPan && (point - origin).LengthSquared < DragThresholdSquared;
        Cancel();
        return menu;
    }

    internal void Cancel() => Active = Panning = false;
}
