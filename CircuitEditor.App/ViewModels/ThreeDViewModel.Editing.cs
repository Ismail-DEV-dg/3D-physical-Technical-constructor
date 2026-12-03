using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Placement;
using CircuitEditor.Core.Scene;
using CommunityToolkit.Mvvm.Input;

namespace CircuitEditor.App.ViewModels;

public sealed partial class ThreeDViewModel
{
    internal event EventHandler? EditCancelled;
    internal event EventHandler? EditPreviewChanged;
    internal event EventHandler? FocusSelectionRequested;
    internal event EventHandler<double>? ZoomRequested;
    internal int? SpatialRotation { get; set; }

    [RelayCommand]
    private void CancelEdit() => EditCancelled?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void FocusSelection() => FocusSelectionRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void ZoomEdit(string direction) => ZoomRequested?.Invoke(this, direction == "in" ? .85 : 1 / .85);

    [RelayCommand]
    private void ToggleWire()
    {
        if (Mockup is not { } mockup || Project is not { CanEdit: true, InGesture: false } project) return;
        var start = !project.Wiring.IsWiring;
        if (start) ShowWires = true;
        mockup.SelectToolCommand.Execute(start ? "Wire" : "Select");
    }

    internal void Route(CanvasAction action, LayoutPoint point = default, LayoutPoint? pointer = null,
        string? definitionId = null, int? rotation = null, bool rightClick = false,
        MockupNote? noteTarget = null, NoteResizeHandle noteHandle = NoteResizeHandle.None, bool doubleClick = false)
    {
        if (Mockup is not { } layout) return;
        layout.InputCommand.Execute(new(action, layout.OffsetX + PhysicalSettings.ToPixels(point.X) * layout.Zoom,
            layout.OffsetY + PhysicalSettings.ToPixels(point.Y) * layout.Zoom, DefinitionId: definitionId,
            DoubleClick: doubleClick, PlacementRotation: rotation, WindowPointer: pointer,
            RightClick: rightClick, NoteTarget: noteTarget, NoteHandle: noteHandle));
    }

    internal bool CanMove(SceneNode node) => Project is { InGesture: false } project &&
        (node.Layer == SceneLayer.Breadboard ? project.CanEdit :
            node.Layer is SceneLayer.Component or SceneLayer.Board &&
            project.Components.FirstOrDefault(part => part.Model.Id == node.Id) is { } part && !project.IsComponentLocked(part));

    internal bool MovePart(SceneNode node, LayoutPoint delta, int angle)
    {
        if (!CanMove(node) || Project is not { } project || Mockup is not { } mockup ||
            !project.BeginGesture("Размещение в 3D", allowDuringSimulation: true)) return false;
        if (node.Layer == SceneLayer.Breadboard && mockup.Board is { } board)
        {
            project.Model.TransformBoard(board.Id, PhysicalSettings.SnapFree(board.X + delta.X),
                PhysicalSettings.SnapFree(board.Y + delta.Y), (board.Rotation + angle) % ComponentPlacement.FullRotation);
        }
        else if (project.Components.FirstOrDefault(part => part.Model.Id == node.Id) is { } part)
        {
            var pose = part.MockupPlacement;
            if (!mockup.TryPlace(part, new ComponentPlacement(pose.X + delta.X, pose.Y + delta.Y,
                    (pose.Rotation + angle) % ComponentPlacement.FullRotation, pose.SpanHoles)))
            {
                project.CancelGesture();
                return false;
            }
        }
        project.EndGesture();
        project.Refresh();
        return true;
    }

    internal PalettePlacementPreview? PreviewMove(SceneNode node, LayoutPoint delta) =>
        Mockup is { } mockup && Project?.Components.FirstOrDefault(part => part.Model.Id == node.Id) is { } part
            ? mockup.PreviewMove(part, new(part.MockupPlacement.X + delta.X, part.MockupPlacement.Y + delta.Y,
                (part.MockupPlacement.Rotation + (SpatialRotation ?? 0)) % ComponentPlacement.FullRotation, part.MockupPlacement.SpanHoles))
            : null;

    [RelayCommand]
    private void RotateEdit()
    {
        if (SpatialRotation is { } angle)
        {
            SpatialRotation = (angle + ComponentPlacement.RotationStep) % ComponentPlacement.FullRotation;
            EditPreviewChanged?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (SelectBoardForEdit()) Route(CanvasAction.Rotate);
        else if (boardId is null) Route(CanvasAction.Rotate);
        EditPreviewChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void DeleteEdit()
    {
        if (SelectBoardForEdit()) Mockup?.BoardInteraction.Remove();
        else if (boardId is null) Route(CanvasAction.Delete);
    }

    private bool SelectBoardForEdit() => boardId is not null && Project?.CanEdit == true && Mockup?.Board is { } board &&
        Mockup.BoardInteraction.SelectForMenu(new(board.X, board.Y));
}
