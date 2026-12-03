using CircuitEditor.App.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Simulation;

namespace CircuitEditor.App.Controls;

public sealed class BreadboardSurface : FrameworkElement
{
    private readonly PinHoverOverlay hover=new();
    protected override int VisualChildrenCount=>1;
    protected override Visual GetVisualChild(int index)=>index==0?hover:throw new ArgumentOutOfRangeException(nameof(index));
    internal string? HoveredContact=>hover.ActiveKey;
    private const double MinimumCullingPaddingMm = 6;
    private readonly ComponentDrawingCache components = new();
    private readonly DisplayDrawingCache displays = new();
    private readonly ComponentGeometryCache geometry = new();
    private readonly BreadboardDrawingCache breadboard = new();
    private readonly WireDrawingCache wires = new();
    private readonly ToolTip tip = new() { Placement = PlacementMode.MousePoint, IsHitTestVisible = false, Focusable = false };
    private Point? splitterHover;
    public static readonly DependencyProperty SceneProperty = DependencyProperty.Register(nameof(Scene),
        typeof(BreadboardViewModel), typeof(BreadboardSurface), new FrameworkPropertyMetadata(null,
            FrameworkPropertyMetadataOptions.AffectsRender, (owner, _) => ((BreadboardSurface)owner).ClearDrawings()));
    public static readonly DependencyProperty RevisionProperty = DependencyProperty.Register(nameof(Revision),
        typeof(int), typeof(BreadboardSurface), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender,(owner,_)=>((BreadboardSurface)owner).RefreshHover()));
    public static readonly DependencyProperty BackgroundProperty = DependencyProperty.Register(nameof(Background),
        typeof(Brush), typeof(BreadboardSurface), new FrameworkPropertyMetadata(Brushes.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty SimulationProperty = DependencyProperty.Register(nameof(Simulation),
        typeof(SimulationState), typeof(BreadboardSurface), new FrameworkPropertyMetadata(null,
            (owner, change) => ((BreadboardSurface)owner).RefreshSimulation(
                (SimulationState?)change.OldValue, (SimulationState?)change.NewValue)));
    public static readonly DependencyProperty ShowVoltageProperty = DependencyProperty.Register(nameof(ShowVoltage),
        typeof(bool), typeof(BreadboardSurface), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty ShowCurrentProperty = DependencyProperty.Register(nameof(ShowCurrent),
        typeof(bool), typeof(BreadboardSurface), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public SimulationState? Simulation { get => (SimulationState?)GetValue(SimulationProperty); set => SetValue(SimulationProperty, value); }
    public bool ShowVoltage { get => (bool)GetValue(ShowVoltageProperty); set => SetValue(ShowVoltageProperty, value); }
    public bool ShowCurrent { get => (bool)GetValue(ShowCurrentProperty); set => SetValue(ShowCurrentProperty, value); }
    public BreadboardViewModel? Scene { get => (BreadboardViewModel?)GetValue(SceneProperty); set => SetValue(SceneProperty, value); }
    public int Revision { get => (int)GetValue(RevisionProperty); set => SetValue(RevisionProperty, value); }
    public Brush Background { get => (Brush)GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }
    public BreadboardSurface()
    {
        AddVisualChild(hover);
        tip.SetResourceReference(Control.BackgroundProperty, "PanelBrush");
        tip.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        Unloaded += (_, _) => { tip.IsOpen = false; hover.Update(null); ClearDrawings(); };
    }
    private void ClearDrawings() { hover.Update(null); components.Clear(); displays.Clear(); breadboard.Clear(); }
    public string? GetPinToolTip(Point point) => GetPinToolTip(point, out _);

    private string? GetPinToolTip(Point point, out bool splitter)
    {
        splitter = false;
        if (Scene is not { } scene) return null;
        var x = PhysicalSettings.ToMillimeters((point.X - scene.OffsetX) / scene.Zoom);
        var y = PhysicalSettings.ToMillimeters((point.Y - scene.OffsetY) / scene.Zoom);
        return PhysicalPinToolTips.Find(scene, x, y, out splitter);
    }

    private void RefreshSplitterToolTip()
    {
        if (!tip.IsOpen || splitterHover is not { } point) return;
        if (GetPinToolTip(point, out var isSplitter) is { } description && isSplitter)
        {
            if (!Equals(description, tip.Content)) tip.Content = description;
            return;
        }
        splitterHover = null;
        tip.IsOpen = false;
    }

    private void RefreshSimulation(SimulationState? before, SimulationState? after)
    {
        RefreshSplitterToolTip();
        if (SimulationDrawing.HasVisualChanges(before, after, ShowVoltage, ShowCurrent)) InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        if (ActualWidth <= 0 || ActualHeight <= 0 || Scene is not { } scene) return;
        hover.Clip=new RectangleGeometry(new Rect(RenderSize));
        dc.PushClip(new RectangleGeometry(new Rect(RenderSize)));
        dc.DrawRectangle(Background, null, new Rect(RenderSize));
        var scale = scene.Zoom * PhysicalSettings.PixelsPerMillimeter;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, scene.OffsetX, scene.OffsetY));
        var viewport = new Core.Layout.LayoutRect(-scene.OffsetX / scale, -scene.OffsetY / scale,
            RenderSize.Width / scale, RenderSize.Height / scale);
        var pitch = scene.Board?.Definition.HolePitch ?? PhysicalSettings.FreeGridMm;
        if (scene.Board is { } board)
            breadboard.Draw(dc, board, scene);
        else if (scene.BoardPreview is { } previewBoard)
        {
            dc.PushOpacity(.55);
            breadboard.Draw(dc, previewBoard, scene);
            dc.Pop();
        }
        foreach (var item in scene.Project.Components)
        {
            var pose = scene.PlacementOf(item);
            var drawing = geometry.Get(item.Footprint, pose, pitch);
            var bounds = drawing.Bounds;
            // Include lead rings and the selected reference above the body, at every rotation.
            var padding = Math.Max(MinimumCullingPaddingMm,
                item.IsSelected ? (item.Reference.Length + item.Model.Value.Length + 2) * RealComponentDrawing.ReferenceFontSizeMm : 0);
            if (!viewport.Intersects(new(bounds.X - padding, bounds.Y - padding,
                bounds.Width + 2 * padding, bounds.Height + 2 * padding))) continue;
            dc.PushTransform(drawing.Transform);
            dc.DrawDrawing(components.Get(item, pose, pitch));
            var signal = Simulation?.Components.GetValueOrDefault(item.Model.Id);
            SimulationDrawing.Component(dc, item, signal, displays);
            RealComponentDrawing.DrawSelection(dc, item, pose, pitch,
                scene.Preview is { Success: false } && item.IsSelected, signal?.Angle);
            dc.Pop();
            if (item.IsSelected)
            {
                var label = item.Footprint.Renderer == "axial-resistor" ? $"{item.Reference}  {item.Model.Value}" : item.Reference;
                DrawBadge(dc, label, new(bounds.X, bounds.Y - 3), RealComponentDrawing.ReferenceFontSizeMm);
            }
            if (scene.ShowWireLabels && item.Footprint.Contacts.Count <= 8)
            {
                foreach (var contact in item.Footprint.Contacts)
                {
                    var position = ContactGeometry.World(item.Footprint, contact, pose, pitch);
                    var label = item.Model.Definition.Pins.FirstOrDefault(pin => pin.Id == contact.ElectricalPinId)?.Name;
                    DrawBadge(dc, label ?? contact.Id, new(position.X + .45, position.Y + .4), 1.25);
                }
            }
        }
        WireDrawing.Draw(dc, scene, simulation: Simulation, showVoltage: ShowVoltage, showCurrent: ShowCurrent, cache: wires,
            viewport: viewport);
        if (scene.PalettePreview is { } preview)
            PalettePreviewDrawing.Draw(dc, preview, scene.Board, pitch);
        else if (scene.HeldPlacementPreview is { } held)
            PalettePreviewDrawing.Draw(dc, held, scene.Board, pitch);
        if (scene.IsNetInspectionActive)
            NetInspectionDrawing.Draw(dc, scene, viewport, wires, TryFindResource("WarningBrush") as Brush ?? Brushes.Gold);
        foreach (var note in scene.Project.Model.MockupNotes)
        {
            var displayed = scene.DisplayNote(note);
            NoteDrawing.Draw(dc, displayed, displayed.X, displayed.Y);
        }
        if (scene.SelectedNote is { } selected && !scene.IsNoteModeHighlighted)
        {
            var box = NoteDrawing.WorldBounds(scene.DisplayNote(selected));
            var ink = TryFindResource("AccentBrush") as Brush ?? Brushes.DeepSkyBlue;
            var pen = new Pen(ink, 1 / scale);
            dc.DrawRectangle(null, pen, box);
            DrawHandle(NoteDrawing.RightHandle(box));
            DrawHandle(box.BottomRight);

            void DrawHandle(Point center)
            {
                var radius = 3.5 / scale;
                dc.DrawRectangle(Background, pen, new Rect(center.X - radius, center.Y - radius, 2 * radius, 2 * radius));
            }
        }
        if (scene.RulerStart is { } start && scene.RulerEnd is { } end)
        {
            var ink = PhysicalDrawing.Ink("#FFD47A");
            dc.DrawLine(new Pen(PhysicalDrawing.Ink("#222632"), .85), new Point(start.X, start.Y), new Point(end.X, end.Y));
            dc.DrawLine(new Pen(ink, .4) { DashStyle = DashStyles.Dash }, new Point(start.X, start.Y), new Point(end.X, end.Y));
            var dx = end.X - start.X;
            var dy = end.Y - start.Y;
            DrawBadge(dc, $"{Math.Sqrt(dx * dx + dy * dy):0.##} мм", new(end.X + 1.5, end.Y - 4), 2.3);
        }
        AnalysisDrawing.Draw(dc,scene.Project,true);
        VoltageDrawing.Draw(dc,scene.Project,true);
        dc.Pop(); dc.Pop();
    }

    private void DrawBadge(DrawingContext dc, string label, Point position, double size)
    {
        const double padding = .42;
        var foreground = TryFindResource("TextBrush") as Brush ?? Brushes.White;
        var background = TryFindResource("PanelBrush") as Brush ?? Brushes.Black;
        var border = TryFindResource("LineBrush") as Brush ?? Brushes.Gray;
        var text = WpfTextMeasurer.Format(label, size, foreground);
        dc.DrawRoundedRectangle(background, new Pen(border, .18),
            new Rect(position.X - padding, position.Y - padding, text.Width + 2 * padding, text.Height + 2 * padding), .45, .45);
        dc.DrawText(text, position);
    }
    private void RefreshHover()
    {
        if (splitterHover is not null) RefreshSplitterToolTip();
        else if (Scene?.Project.Wiring.HoveredId is not null) tip.IsOpen = false;
        if(IsMouseOver && Mouse.LeftButton==MouseButtonState.Released && Mouse.RightButton==MouseButtonState.Released && Mouse.MiddleButton==MouseButtonState.Released)UpdateContactHover(Mouse.GetPosition(this));
        else hover.Update(null);
    }
    internal void UpdateContactHover(Point point)
    {
        if(Scene is not { } scene){hover.Update(null);return;}
        var world=new Core.Layout.LayoutPoint(PhysicalSettings.ToMillimeters((point.X-scene.OffsetX)/scene.Zoom),PhysicalSettings.ToMillimeters((point.Y-scene.OffsetY)/scene.Zoom));
        var target=PhysicalContactHover.Find(scene,world);
        if(target is { } t)hover.Update(t.Key,new Point(PhysicalSettings.ToPixels(t.Position.X)*scene.Zoom+scene.OffsetX,PhysicalSettings.ToPixels(t.Position.Y)*scene.Zoom+scene.OffsetY),Math.Max(3,PhysicalSettings.ToPixels(.7)*scene.Zoom));
        else hover.Update(null);
    }
    protected override void OnMouseMove(MouseEventArgs args)
    {
        base.OnMouseMove(args);
        if (Scene is not { } scene || args.LeftButton != MouseButtonState.Released
            || args.RightButton != MouseButtonState.Released || args.MiddleButton != MouseButtonState.Released)
        { splitterHover = null; hover.Update(null);tip.IsOpen = false; Interaction.StatusHints.Report(this, null); return; }
        var point = args.GetPosition(this);
        UpdateContactHover(point);
        var pinText = GetPinToolTip(point, out var isSplitter);
        splitterHover = isSplitter ? point : null;
        if (scene.Project.Wiring.HoveredId is { } wireId && !isSplitter &&
            scene.Project.Model.Circuit.Wires.FirstOrDefault(wire => wire.Id == wireId) is { } wire)
        {
            Interaction.StatusHints.Report(this, $"Перемычка · {scene.Project.Wiring.DescribeWire(wire)}");
            tip.IsOpen = false;
            return;
        }
        var x = PhysicalSettings.ToMillimeters((point.X - scene.OffsetX) / scene.Zoom);
        var y = PhysicalSettings.ToMillimeters((point.Y - scene.OffsetY) / scene.Zoom);
        Cursor = scene.NoteHandleAt(new(x, y)) switch
        {
            Interaction.NoteResizeHandle.Right => Cursors.SizeWE,
            Interaction.NoteResizeHandle.Corner => Cursors.SizeNWSE,
            _ => null
        };
        if (Cursor is not null)
        {
            Interaction.StatusHints.Report(this, Cursor == Cursors.SizeWE ? "Потяните, чтобы изменить ширину подписи."
                : "Потяните за угол, чтобы изменить ширину и высоту подписи.");
            tip.IsOpen = false;
            return;
        }
        var item = scene.Project.Components.LastOrDefault(item => scene.Hit(item, x, y));
        string? text = pinText ?? (item is null ? null : $"{item.Reference} · {item.Name}");
        if (text is null && scene.Board is { } board)
        {
            var hole = board.Definition.Holes.FirstOrDefault(hole =>
                Math.Abs(Core.Breadboards.BreadboardGeometry.World(board,hole.Position).X - x) <= PhysicalSettings.HoleSnapToleranceMm
                && Math.Abs(Core.Breadboards.BreadboardGeometry.World(board,hole.Position).Y - y) <= PhysicalSettings.HoleSnapToleranceMm);
            if (hole is not null)
            {
                var occupied = scene.Project.Model.Bindings.Any(binding => binding.BoardId == board.Id && binding.HoleId == hole.Id);
                text = $"{hole.Id} · {hole.GroupId} · {(occupied ? "занято" : "свободно")}";
            }
        }
        var world = new Core.Layout.LayoutPoint(x, y);
        var summary = scene.NoteAt(world) is { } note ? $"Подпись «{note.Text}» · потяните для переноса, ПКМ для правки."
            : item is not null && pinText is null ? $"{item.Reference} · {item.Name}. {item.Model.Definition.Description}"
            : text ?? (scene.Board is { } panel && Core.Breadboards.BreadboardGeometry.Contains(panel, world)
                ? "Макетная плата · вставляйте выводы деталей и провода в отверстия."
                : "Макет · размещайте детали, прокладывайте перемычки и добавляйте подписи.");
        Interaction.StatusHints.Report(this, summary);
        if (text is null) { tip.IsOpen = false; return; }
        tip.PlacementTarget = this;
        if (!Equals(tip.Content, text)) tip.Content = text;
        if (!tip.IsOpen) tip.IsOpen = true;
    }
    protected override void OnMouseLeave(MouseEventArgs args)
    {
        Cursor = null;
        Interaction.StatusHints.Report(this, null);
        splitterHover = null;
        hover.Update(null);
        tip.IsOpen = false;
        if (Scene is { } scene && scene.Project.Wiring.HoveredId is not null)
        {
            scene.Project.Wiring.HoveredId = null;
            scene.Revision++;
        }
        base.OnMouseLeave(args);
    }
    protected override void OnMouseDown(MouseButtonEventArgs args) { splitterHover = null; hover.Update(null);tip.IsOpen = false; base.OnMouseDown(args); }
}
