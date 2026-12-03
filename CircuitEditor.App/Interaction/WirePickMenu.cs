using System.Windows.Controls;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Wiring;

namespace CircuitEditor.App.Interaction;

internal static class WirePickMenu
{
    internal static void Add(ContextMenu menu, ProjectViewModel project, IEnumerable<Guid> wires,
        IEnumerable<WireEndpoint> contacts, LayoutPoint point, Action? selected = null, bool orthogonal = false,
        bool previewWires = false)
    {
        var editor = project.Wiring;
        foreach (var id in wires.Distinct())
        {
            if (project.Model.Circuit.Wires.FirstOrDefault(wire => wire.Id == id) is not { } wire) continue;
            var entry = new MenuItem { Header = $"Провод  {editor.DescribeWire(wire)}", IsCheckable = true,
                IsChecked = editor.Selected?.Id == wire.Id };
            if (previewWires)
            {
                entry.MouseEnter += (_, _) => editor.PreviewMenuWire(id);
                entry.MouseLeave += (_, _) => { if (editor.MenuPreviewId == id) editor.PreviewMenuWire(null); };
            }
            entry.Click += (_, _) =>
            {
                editor.Cancel();
                project.Select(null);
                editor.SelectForInspection(wire.Id);
                project.InvalidatePresentation();
                selected?.Invoke();
            };
            menu.Items.Add(entry);
        }
        if (previewWires) menu.Closed += (_, _) => editor.PreviewMenuWire(null);
        if (!project.CanEdit) return;
        foreach (var contact in contacts.Distinct())
        {
            var entry = new MenuItem { Header = $"Контакт  {editor.DescribeEndpoint(contact)}" };
            entry.Click += (_, _) =>
            {
                var position = orthogonal ? WireGeometry.Resolve(project.Model, contact) ?? point : point;
                editor.PickContact(contact, position, orthogonal);
                project.InvalidatePresentation();
                selected?.Invoke();
            };
            menu.Items.Add(entry);
        }
    }
}
