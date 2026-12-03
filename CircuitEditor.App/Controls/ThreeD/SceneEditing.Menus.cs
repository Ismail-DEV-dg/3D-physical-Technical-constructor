using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Scene;

namespace CircuitEditor.App.Controls.ThreeD;

internal sealed partial class SceneEditing
{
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
        if (picking.ContactsAt(point).FirstOrDefault() is { } endpoint)
            return $"Контакт {project.Wiring.DescribeEndpoint(endpoint)} · к нему можно подключить провод.";
        if (node is { Layer: SceneLayer.Component or SceneLayer.Board } &&
            project.Components.FirstOrDefault(part => part.Model.Id == node.Id) is { } item)
            return $"{item.Reference} · {item.Name}. {item.Model.Definition.Description}";
        if (node?.Layer == SceneLayer.Breadboard)
            return "Макетная плата · вставляйте выводы деталей в отверстия; свободная кромка служит для перемещения.";
        return null;
    }

    internal string? HoverLabel(Point point)
    {
        if (owner.Workspace is not { Project: { } project } vm) return null;
        if (vm.Mockup?.ShowWireLabels == true && picking.ContactsAt(point).FirstOrDefault() is { } contact)
            return project.Wiring.DescribeEndpoint(contact);
        if (owner.Find(point) is not { Layer: SceneLayer.Wire } node ||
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
