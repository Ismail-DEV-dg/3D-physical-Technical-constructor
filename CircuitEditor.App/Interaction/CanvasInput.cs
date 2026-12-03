using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;

namespace CircuitEditor.App.Interaction;

public sealed record CanvasInput(CanvasAction Action, double X = 0, double Y = 0,
    int Delta = 0, bool Control = false, bool Pan = false, string? DefinitionId = null, bool DoubleClick = false,
    bool RightClick = false, int? PlacementRotation = null, LayoutPoint? WindowPointer = null,
    MockupNote? NoteTarget = null, NoteResizeHandle NoteHandle = NoteResizeHandle.None)
{
    private const double DragThresholdDip = 4;

    internal LayoutPoint GesturePoint => WindowPointer ?? new(X, Y);

    internal bool ExceedsDragThreshold(LayoutPoint start) =>
        Math.Abs(GesturePoint.X - start.X) >= DragThresholdDip || Math.Abs(GesturePoint.Y - start.Y) >= DragThresholdDip;
}
