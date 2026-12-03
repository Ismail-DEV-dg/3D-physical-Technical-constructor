using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Media3D;
using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Scene;
using CircuitEditor.Core.Wiring;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed partial class SceneEditing
{
    internal (WireEndpoint Endpoint, Point Center, string Summary, string Tip)? HoverContact(Point pointer)
    {
        if (owner.Workspace?.Mockup is not { } mockup || owner.Viewport is not { } viewport ||
            owner.Camera is not ProjectionCamera camera) return null;
        foreach (var endpoint in picking.ContactsAt(pointer))
        {
            if (picking.Anchor(endpoint) is not { } anchor) continue;
            var center = picking.Project(anchor);
            if (!new Rect(viewport.RenderSize).Contains(center)) continue;
            if (owner.FindSurface(center, ignoreWires: true) is { } front &&
                ContactIsOccluded(SceneEditPicking.RenderPoint(anchor), front, camera.LookDirection)) continue;
            if (PhysicalPinToolTips.Describe(mockup, endpoint, detailed: false) is not { } summary) continue;
            var tip = mockup.ShowWireLabels ? PhysicalPinToolTips.Describe(mockup, endpoint, detailed: true) ?? summary : summary;
            return (endpoint, viewport.TranslatePoint(center, owner), summary, tip);
        }
        return null;
    }

    internal static bool ContactIsOccluded(Point3D contact, Point3D surface, Vector3D lookDirection)
    {
        // Allow the near lip of a socket to overlap the contact centre at an oblique angle.
        const double socketLipToleranceMm = .8;
        return Vector3D.DotProduct(contact - surface, lookDirection) > socketLipToleranceMm * lookDirection.Length;
    }

    internal string? HoverDescription(Point point, SceneNode? node)
    {
        if (owner.Workspace?.Project is not { } project) return null;
        if (PickNote(point, includeHandles: true) is { } note)
            return note.Handle switch
            {
                NoteResizeHandle.Right => "Потяните, чтобы изменить ширину подписи.",
                NoteResizeHandle.Corner => "Потяните за угол, чтобы изменить ширину и высоту подписи.",
                _ => $"Подпись «{note.Note.Text}» · ПКМ открывает редактор текста и цвета."
            };
        if (node is { Layer: SceneLayer.Component or SceneLayer.Board } &&
            project.Components.FirstOrDefault(part => part.Model.Id == node.Id) is { } item)
            return $"{item.Reference} · {item.Name}. {item.Model.Definition.Description}";
        if (node?.Layer == SceneLayer.Breadboard)
            return "Макетная плата · вставляйте выводы деталей в отверстия; свободная кромка служит для перемещения.";
        return null;
    }

    internal string? HoverLabel(SceneNode? node)
    {
        if (owner.Workspace is not { Project: { } project } vm) return null;
        if (node is not { Layer: SceneLayer.Wire } ||
            project.Model.Circuit.Wires.FirstOrDefault(wire => wire.Id == node.Id) is not { } wire) return null;
        var label = project.Wiring.DescribeWire(wire);
        if (vm.Simulation is { } simulation && simulation.State.Wires.GetValueOrDefault(node.Id) is { } signal)
        {
            if (simulation.ShowVoltage && signal.Voltage is double volts) label += $" · {volts:0.##} В";
            if (simulation.ShowCurrent && signal.Current is double amps) label += $" · {amps * 1000:0.##} мА";
        }
        return label;
    }

    internal void Context(Point point)
    {
        if (owner.Workspace is not { Project: { InGesture: false } project, Mockup: { } mockup } vm ||
            mockup.IsEditingNote) return;
        if (PickNote(point, includeHandles: false) is { } annotation)
        {
            vm.Route(CanvasAction.Up, new(annotation.Position.X, annotation.Position.Y), new(point.X, point.Y),
                rightClick: true, noteTarget: annotation.Note);
            if (mockup.IsEditingNote) OpenNoteEditor(vm);
            UpdatePreview(point);
            return;
        }
        var menu = new ContextMenu { PlacementTarget = owner, Placement = PlacementMode.MousePoint };
        var wires = picking.WiresAt(point);
        var contacts = picking.ContactsAt(point);
        var world = PlacementPoint(point) ?? default;
        WirePickMenu.Add(menu, project, wires.Select(hit => hit.Node.Id), contacts, world, () => UpdatePreview(point), orthogonal: true);
        var node = owner.Find(point);
        if (node is { Layer: SceneLayer.Component or SceneLayer.Board } &&
            project.Components.FirstOrDefault(part => part.Model.Id == node.Id) is { } part)
        {
            var locked = project.IsComponentLocked(part);
            vm.Pick(node.Id, node.Layer);
            if (!locked && part.ShowsColor) CanvasContextMenu.AddColor(menu, owner, project.ColorForLed(part.Model.Id));
            if (!locked || vm.Simulation?.RuntimeInputs is not null)
                CanvasContextMenu.AddProperties(menu, owner, new(CanvasAction.Down, point.X, point.Y), project, vm.Simulation);
        }
        else if (wires.Count == 1 && project.CanEdit)
        {
            vm.Pick(wires[0].Node.Id, SceneLayer.Wire);
            CanvasContextMenu.AddColor(menu, owner, project.Wiring.ColorForWire(wires[0].Node.Id));
            CanvasContextMenu.AddProperties(menu, owner, new(CanvasAction.Down, point.X, point.Y), project, vm.Simulation);
        }
        else if (node?.Layer == SceneLayer.Breadboard && project.CanEdit)
        {
            var remove = new MenuItem { Header = "Удалить макетную плату" };
            remove.Click += (_, _) =>
            {
                vm.Pick(node.Id, node.Layer);
                vm.DeleteEditCommand.Execute(null);
            };
            menu.Items.Add(remove);
        }
        if (menu.HasItems) menu.IsOpen = true;
    }

    internal bool PaletteDrag(DragEventArgs args, CanvasAction action)
    {
        if (PaletteDragBehavior.ActiveDrag is not { } payload || owner.Viewport is not { } viewport ||
            args.Data.GetData(CanvasInputBehavior.DragFormat) is not string id || payload.DefinitionId != id ||
            owner.Workspace is not { Project: { InGesture: false }, Mockup: { } mockup } vm) return false;
        var screen = args.GetPosition(viewport);
        var world = PlacementPoint(screen);
        args.Effects = world is null ? DragDropEffects.None : DragDropEffects.Copy;
        if (action == CanvasAction.DropPreview)
        {
            payload.CurrentRotation = () => mockup.PalettePreview?.Pose.Rotation;
            payload.RefreshTarget = ended => PreviewDrop(ended ? CanvasAction.DropLeave : CanvasAction.DropPreview);
            PreviewDrop(CanvasAction.DropPreview);
        }
        else
        {
            payload.CurrentRotation = null;
            payload.RefreshTarget = null;
            PreviewDrop(action);
        }
        return true;

        void PreviewDrop(CanvasAction next)
        {
            if (next == CanvasAction.DropLeave || world is null)
            {
                vm.Route(CanvasAction.DropLeave);
                ClearPreview();
                return;
            }
            vm.Route(next, world.Value, new LayoutPoint(screen.X, screen.Y), id, payload.Rotation);
            UpdatePreview(screen);
        }
    }
}
