using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using CircuitEditor.App.Controls;
using CircuitEditor.App.ViewModels;
using CircuitEditor.App.Views;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Wiring;

namespace CircuitEditor.App.Interaction;

internal static class CanvasContextMenu
{
    private static readonly DependencyProperty PressPointProperty =
        DependencyProperty.RegisterAttached("PressPoint", typeof(LayoutPoint?), typeof(CanvasContextMenu));

    internal static void Press(FrameworkElement surface, LayoutPoint point) =>
        surface.SetValue(PressPointProperty, (LayoutPoint?)point);

    internal static bool IsClick(FrameworkElement surface, CanvasInput input) =>
        surface.GetValue(PressPointProperty) is LayoutPoint start && !input.ExceedsDragThreshold(start);

    internal static void Open(FrameworkElement surface, CanvasInput input)
    {
        var isClick = IsClick(surface, input);
        surface.ClearValue(PressPointProperty);
        if (!isClick) return;

        var menu = new ContextMenu { PlacementTarget = surface, Placement = PlacementMode.MousePoint };
        if (surface is BreadboardSurface { Scene: { IsEditingNote: false } mockup })
        {
            var point = new LayoutPoint(PhysicalSettings.ToMillimeters((input.X - mockup.OffsetX) / mockup.Zoom),
                PhysicalSettings.ToMillimeters((input.Y - mockup.OffsetY) / mockup.Zoom));
            var hits = mockup.Project.Wiring.Hits(point).ToArray();
            var contact = WireGeometry.Nearest(mockup.Project.Model, point);
            if (hits.Length > 1 || hits.Length == 1 && contact is not null)
            {
                WirePickMenu.Add(menu, mockup.Project, hits.Select(wire => wire.Id),
                    contact is null ? [] : [contact], point, previewWires: true);
            }
            var (colors, board, properties) = mockup.ContextAt(input.X, input.Y);
            if (colors is not null) AddColor(menu, surface, colors);
            if (properties) AddProperties(menu, surface, input, mockup.Project, mockup.Simulation, mockup.SelectedComponentScreenBounds());
            if (board is not null)
                menu.Items.Add(new MenuItem { Header = "Удалить макетную плату", Command = board.RemoveCommand,
                    ToolTip = "Провода к отверстиям удалятся. Детали останутся на холсте." });
        }
        else if (surface is SchematicSurface { Scene: { } schematic } &&
                 schematic.SelectForProperties(input.X, input.Y) is { } component)
        {
            if (component.ShowsColor) AddColor(menu, surface, schematic.Project.ColorForLed(component.Model.Id));
            AddProperties(menu, surface, input, schematic.Project);
        }
        if (menu.HasItems) menu.IsOpen = true;
    }

    internal static void AddColor(ContextMenu menu, FrameworkElement surface, ColorPaletteViewModel colors)
    {
        var item = new MenuItem { Header = "Изменить цвет" };
        var position = Mouse.GetPosition(surface);
        item.Click += (_, _) => surface.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!surface.IsVisible) return;
            var popup = new Popup
            {
                PlacementTarget = surface, Placement = PlacementMode.RelativePoint,
                HorizontalOffset = position.X, VerticalOffset = position.Y,
                AllowsTransparency = true, StaysOpen = false,
                Child = new ColorPaletteEditorView { DataContext = colors }
            };
            popup.SetBinding(Popup.IsOpenProperty, new System.Windows.Data.Binding(nameof(ColorPaletteViewModel.IsOpen))
            { Source = colors, Mode = System.Windows.Data.BindingMode.TwoWay });
            void CloseWhenHidden(object sender, DependencyPropertyChangedEventArgs args)
            { if (!surface.IsVisible) colors.CancelCommand.Execute(null); }
            surface.IsVisibleChanged += CloseWhenHidden;
            popup.Closed += (_, _) => surface.IsVisibleChanged -= CloseWhenHidden;
            colors.OpenCommand.Execute(null);
        }));
        menu.Items.Add(item);
    }

    internal static void AddProperties(ContextMenu menu, FrameworkElement surface, CanvasInput input,
        ProjectViewModel project, SimulationViewModel? simulation = null, LayoutRect? bounds = null)
    {
        var item = new MenuItem { Header = "Свойства" };
        item.Click += (_, _) => surface.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!surface.IsVisible) return;
            var view = new PropertiesView { DataContext = project, Tag = simulation, Focusable = true };
            var popup = new Popup
            {
                PlacementTarget = surface,
                Placement = PlacementMode.Custom,
                CustomPopupPlacementCallback = (size, target, _) =>
                    PlaceProperties(size, target, input, bounds),
                AllowsTransparency = true,
                StaysOpen = false,
                Child = view
            };
            void CloseWhenUnloaded(object sender, RoutedEventArgs args) => popup.IsOpen = false;
            surface.Unloaded += CloseWhenUnloaded;
            popup.Closed += (_, _) => surface.Unloaded -= CloseWhenUnloaded;
            view.KeyDown += (_, args) =>
            {
                if (args.Key != Key.Escape) return;
                popup.IsOpen = false;
                surface.Focus();
                args.Handled = true;
            };
            popup.IsOpen = true;
            view.Focus();
        }));
        menu.Items.Add(item);
    }

    private static CustomPopupPlacement[] PlaceProperties(Size size, Size target, CanvasInput input, LayoutRect? bounds)
    {
        const double gap = 10;
        var top = Math.Clamp(input.Y - size.Height / 2, 0, Math.Max(0, target.Height - size.Height));
        var right = (bounds?.Right ?? input.X) + gap;
        var left = (bounds?.X ?? input.X) - gap - size.Width;
        var rightSide = new CustomPopupPlacement(new Point(right, top), PopupPrimaryAxis.Horizontal);
        var leftSide = new CustomPopupPlacement(new Point(left, top), PopupPrimaryAxis.Horizontal);
        return right + size.Width <= target.Width || left < 0 ? [rightSide, leftSide] : [leftSide, rightSide];
    }
}
