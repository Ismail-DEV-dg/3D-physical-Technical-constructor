using System.ComponentModel;
using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Breadboards;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Placement;
using CircuitEditor.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CircuitEditor.App.ViewModels;

public sealed partial class BreadboardViewModel : WorkspaceViewModel, IDisposable
{
    private readonly IComponentInsertionService insertion;
    private readonly MockupSimulationInput simulationInput;
    public SimulationViewModel? Simulation { get; }
    private ComponentViewModel? dragging;
    private ComponentViewModel? rotatingKnob;
    private double originalKnobAngle;
    private ComponentPlacement? draft;
    private double grabX, grabY, startX, startY, oldOffsetX, oldOffsetY;
    private bool panning;
    private bool componentDragStarted;
    private LayoutPoint componentPress;
    private Guid? selectionId;
    public BreadboardViewModel(ProjectViewModel project, IComponentInsertionService insertion,
        SimulationViewModel? simulation = null, CircuitEditor.Core.Repositories.IQuickAccessRepository? quickAccess = null)
        : base(WorkspaceKind.Mockup, "Макет", "01", "Физический макет", "Breadboard и компоненты")
    {
        Simulation = simulation; simulationInput = new(this);
        BoardInteraction=new BoardInteractionViewModel(this);
        Project = project; this.insertion = insertion;
        this.quickAccess = quickAccess;
        quickIds = (quickAccess?.Load() ?? ["splitter", "resistor", "arduino-uno"])
            .Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        Project.PropertyChanged += OnProjectChanged;
        Project.ProjectReplaced += OnProjectReplaced;
    }
    public BoardInteractionViewModel BoardInteraction {get;}
    public ProjectViewModel Project { get; }
    public BreadboardInstance? Board => Project.Model.Breadboards.FirstOrDefault();
    public InsertionResult? Preview { get; private set; }
    public bool ShowAvailableHoles => dragging?.Footprint.Mounting == "breadboard"
        || Project.SelectedComponent?.Footprint.Mounting == "breadboard";
    public double ZoomPercent => Zoom * 100;
    public ComponentPlacement PlacementOf(ComponentViewModel item) =>
        item == dragging && draft is not null ? draft : item.MockupPlacement;
    internal bool CanRotateDuringDrag => dragging is not null && draft is not null || BoardInteraction.IsDragging;
    internal PalettePlacementPreview? HeldPlacementPreview => dragging is { } item && draft is { } pose && Preview is { } preview
        ? new(item.Footprint, pose, preview) : null;
    public string SpanLabel => Project.SelectedComponent?.Model.SplitterOutputs is not null ? "Выходы" : "Шаг ножек";
    public string SpanUnit => Project.SelectedComponent?.Model.SplitterOutputs is not null ? "" : "отв.";
    public IReadOnlyList<int> SpanOptions => Project.SelectedComponent?.Model.SplitterOutputs is not null
        ? Enumerable.Range(SplitterGeometry.MinimumOutputs, SplitterGeometry.MaximumOutputs - SplitterGeometry.MinimumOutputs + 1).ToArray()
        : Project.SelectedComponent?.Footprint is { IsFlexible: true } footprint
        ? Enumerable.Range(footprint.MinSpan!.Value, footprint.MaxSpan!.Value - footprint.MinSpan.Value + 1).ToArray() : [];
    public bool CanAdjustSpan => !Project.IsSelectedComponentLocked && (Project.SelectedComponent?.Footprint.IsFlexible == true ||
        Project.SelectedComponent?.Model.SplitterOutputs is not null);
    public int SelectedSpan
    {
        get => Project.SelectedComponent is { } item
            ? item.Model.SplitterOutputs ?? (item.MockupPlacement.SpanHoles == 0 ? item.Footprint.DefaultSpan : item.MockupPlacement.SpanHoles) : 0;
        set
        {
            if (!CanAdjustSpan || !SpanOptions.Contains(value) || value == SelectedSpan) return;
            var item = Project.SelectedComponent!;
            if (item.Model.SplitterOutputs is not null)
            {
                if (!Project.BeginGesture("Число выходов разветвителя", allowDuringSimulation: true)) return;
                if (Project.Model.ResizeSplitter(item.Model.Id, value) is { } error) Project.StatusMessage = error;
                else
                {
                    Project.StatusMessage = $"{item.Reference}: выходов {value}.";
                    Project.Refresh();
                }
                Project.EndGesture();
                OnPropertyChanged();
                return;
            }
            var current = item.MockupPlacement;
            if (!Project.BeginGesture("Шаг ножек", allowDuringSimulation: true)) return;
            TryPlace(item, new(current.X, current.Y, current.Rotation, value));
            Project.EndGesture();
            OnPropertyChanged();
        }
    }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ZoomPercent))] private double zoom = 1;
    [ObservableProperty] private double offsetX = 16;
    [ObservableProperty] private double offsetY = 12;
    [ObservableProperty] private double cursorX;
    [ObservableProperty] private double cursorY;
    [ObservableProperty] private int revision;

    public double ViewportWidth { get; private set; }=800;
    public double ViewportHeight { get; private set; }=600;
    [RelayCommand]
    private void Input(CanvasInput input)
    {
        input = RouteTool(input);
        if (Simulation is { } tools)
        {
            if (input.Action == CanvasAction.Cancel && tools.Instruments.CancelPick()) return;
            if (input.Action == CanvasAction.Down && !input.Pan && tools.Instruments.TryPick(new(
                PhysicalSettings.ToMillimeters((input.X - OffsetX) / Zoom),
                PhysicalSettings.ToMillimeters((input.Y - OffsetY) / Zoom)))) return;
        }
        if (!Project.CanEdit && Simulation is { } simulation && input.Action != CanvasAction.Resize)
        {
            CursorX = PhysicalSettings.ToMillimeters((input.X - OffsetX) / Zoom);
            CursorY = PhysicalSettings.ToMillimeters((input.Y - OffsetY) / Zoom);
            if (simulationInput.Handle(input, new(CursorX, CursorY), simulation)) return;
        }
        if (input.Action == CanvasAction.Resize)
        {
            if (input.Y < ViewportHeight && !Project.InGesture)
                WorkspaceViewport.KeepBoardsVisible(this, input.X, input.Y);
            ViewportWidth = input.X;
            ViewportHeight = input.Y;
            return;
        }
        if (input.Action == CanvasAction.DropLeave) { ClearPalettePreview(); return; }
        if (input.Action == CanvasAction.Cancel) { BoardInteraction.Handle(input,new(CursorX,CursorY)); Project.Wiring.Exit(); Cancel(); Revision++; return; }
        if (input.Action == CanvasAction.Rotate) { RotateSelected(); return; }
        if (input.Action == CanvasAction.Delete) { DeleteSelected(); return; }
        CursorX = PhysicalSettings.ToMillimeters((input.X - OffsetX) / Zoom);
        CursorY = PhysicalSettings.ToMillimeters((input.Y - OffsetY) / Zoom);
        if (input.Action == CanvasAction.DropPreview) { PreviewPalette(input); return; }
        if (input.Action == CanvasAction.Drop) { DropFromPalette(input); return; }
        if ((heldNote is not null && RouteNote(input)) || RouteNetInspection(input) || RouteRuler(input) || RouteNote(input)) return;
        var pointer = new LayoutPoint(CursorX, CursorY);
        if (!BoardInteraction.IsDragging && dragging is null && rotatingKnob is null && !panning &&
            Project.Wiring.Handle(input, pointer))
        {
            if (input.Action == CanvasAction.Down) BoardInteraction.ClearSelection();
            Revision++;
            return;
        }
        if (Project.CanEdit && BoardInteraction.Handle(input, pointer)) { Revision++; return; }
        switch (input.Action)
        {
            case CanvasAction.Down:
                if (input.Pan)
                {
                    panning = true; startX = input.X; startY = input.Y; oldOffsetX = OffsetX; oldOffsetY = OffsetY;
                    break;
                }
                dragging = Project.Components.LastOrDefault(item => Hit(item, CursorX, CursorY));
                Project.Select(dragging, input.Control);
                if (dragging is not null && dragging.IsSelected && !Project.IsComponentLocked(dragging) &&
                    Project.BeginGesture("Макет: размещение / ручка", allowDuringSimulation: true))
                {
                    if (dragging.Footprint.RotaryControl is { } knob)
                    {
                        var point = KnobPoint(dragging, CursorX, CursorY);
                        if (point.X * point.X + point.Y * point.Y <= knob.Radius * knob.Radius)
                        {
                            rotatingKnob = dragging; originalKnobAngle = dragging.Model.PotentiometerAngle;
                            dragging = null; TurnKnob(); break;
                        }
                    }
                    draft = dragging.MockupPlacement.Copy();
                    grabX = CursorX - draft.X; grabY = CursorY - draft.Y;
                    componentPress = input.GesturePoint;
                    componentDragStarted = false;
                }
                else dragging = null;
                break;
            case CanvasAction.Move:
                if (panning) { OffsetX = oldOffsetX + input.X - startX; OffsetY = oldOffsetY + input.Y - startY; }
                else if (rotatingKnob is not null) TurnKnob();
                else if (dragging is not null && draft is not null)
                {
                    if (!componentDragStarted && !input.ExceedsDragThreshold(componentPress)) return;
                    componentDragStarted = true;
                    UpdateDraft(new(CursorX - grabX, CursorY - grabY, draft.Rotation, draft.SpanHoles));
                }
                else return; // Cursor/status changes do not change the circuit picture.
                break;
            case CanvasAction.Up:
                if (componentDragStarted && dragging is not null && draft is not null) TryPlace(dragging, draft);
                componentDragStarted = false;
                dragging = null; rotatingKnob = null; draft = null; Preview = null; panning = false;
                break;
            case CanvasAction.Wheel:
                if (dragging is not null || rotatingKnob is not null || panning) break;
                var next = Math.Clamp(Zoom * Math.Pow(1.12, input.Delta / 120d), 0.25, 3);
                OffsetX = input.X - PhysicalSettings.ToPixels(CursorX) * next;
                OffsetY = input.Y - PhysicalSettings.ToPixels(CursorY) * next;
                Zoom = next; OnPropertyChanged(nameof(ZoomPercent));
                break;
            case CanvasAction.SelectAll:
                foreach (var item in Project.Components) item.IsSelected = true;
                break;
        }
        if (input.Action == CanvasAction.Up) Project.EndGesture();
        Revision++;
    }

    public LayoutPoint? ResolveEndpoint(Core.Wiring.WireEndpoint endpoint) =>
        ResolveDraftEndpoint(endpoint) ?? Core.Wiring.WireGeometry.Resolve(Project.Model, endpoint);

    internal LayoutPoint? ResolveDraftEndpoint(Core.Wiring.WireEndpoint endpoint)
    {
        if (endpoint.Kind != Core.Wiring.WireEndpointKind.ComponentContact || dragging is not { } item ||
            draft is null || item.Model.Id != endpoint.OwnerId) return null;
        var contact = item.Footprint.Contacts.FirstOrDefault(c => c.Id == endpoint.TerminalId);
        return contact is null ? null : ContactGeometry.World(item.Footprint, contact, draft, PhysicalSettings.FreeGridMm);
    }

    public bool Hit(ComponentViewModel item, double x, double y)
    {
        var bounds = ComponentBounds(item);
        const double pickPaddingMm = 1.2;
        return x >= bounds.X - pickPaddingMm && x <= bounds.Right + pickPaddingMm
            && y >= bounds.Y - pickPaddingMm && y <= bounds.Bottom + pickPaddingMm;
    }

    private bool OnBoard(ComponentViewModel item, ComponentPlacement pose)
    {
        if (Board is not { } board || item.Footprint.Contacts.Count == 0) return false;
        var point = ContactGeometry.World(item.Footprint, item.Footprint.Contacts[0], pose, board.Definition.HolePitch);
        return BreadboardGeometry.Contains(board,point);
    }

    private ComponentPlacement CaptureHole(ComponentViewModel item, ComponentPlacement pose)
    {
        if (Board is not { } board || item.Footprint.Contacts.Count == 0) return pose;
        var first = ContactGeometry.World(item.Footprint, item.Footprint.Contacts[0], pose, board.Definition.HolePitch);
        var hole = board.Definition.Holes.MinBy(hole =>
            Math.Pow(BreadboardGeometry.World(board,hole.Position).X - first.X, 2) + Math.Pow(BreadboardGeometry.World(board,hole.Position).Y - first.Y, 2))!;
        var dx = BreadboardGeometry.World(board,hole.Position).X - first.X; var dy = BreadboardGeometry.World(board,hole.Position).Y - first.Y;
        return Math.Sqrt(dx * dx + dy * dy) <= PhysicalSettings.HoleCaptureRadiusMm
            ? new ComponentPlacement(pose.X + dx, pose.Y + dy, pose.Rotation, pose.SpanHoles) : pose;
    }

    private void UpdateDraft(ComponentPlacement proposed)
    {
        if (dragging is null) return;
        var plan = PreviewMove(dragging, proposed);
        draft = plan.Pose;
        Preview = plan.Insertion;
    }

    internal PalettePlacementPreview PreviewMove(ComponentViewModel item, ComponentPlacement proposed)
    {
        if (item.Footprint.Mounting != "breadboard" || !OnBoard(item, proposed) || Board is not { } board)
            return new(item.Footprint, proposed, null);
        var captured = CaptureHole(item, proposed);
        var result = insertion.Preview(Project.Model, item.Model.Id, item.Footprint, board.Id, captured);
        return new(item.Footprint, result.Placement ?? captured, result);
    }

    public bool TryPlace(ComponentViewModel item, ComponentPlacement proposed)
    {
        if (Project.IsComponentLocked(item)) return false;
        if (item.Footprint.IsFlexible)
        {
            var span = proposed.SpanHoles == 0 ? item.Footprint.DefaultSpan : proposed.SpanHoles;
            if (span < item.Footprint.MinSpan || span > item.Footprint.MaxSpan)
            { Project.StatusMessage = "Недопустимый шаг ножек."; return false; }
        }
        if (item.Footprint.Mounting == "breadboard" && OnBoard(item, proposed) && Board is { } board)
        {
            var result = insertion.Insert(Project.Model, item.Model.Id, item.Footprint, board.Id, CaptureHole(item, proposed));
            if (!result.Success) { Project.StatusMessage = result.Error!; return false; }
            Project.StatusMessage = $"{item.Reference}: все контакты вставлены.";
        }
        else
        {
            Project.Model.Detach(item.Model.Id);
            Project.Model.MockupLayout.Set(item.Model.Id, new ComponentPlacement(
                PhysicalSettings.SnapFree(proposed.X), PhysicalSettings.SnapFree(proposed.Y), proposed.Rotation, proposed.SpanHoles));
            Project.StatusMessage = $"{item.Reference}: свободное размещение рядом с платой.";
        }
        Project.Refresh();
        return true;
    }

    [RelayCommand]
    private void RotateSelected()
    {
        if (RotatePendingPlacement()) return;
        if (dragging is not null && draft is { } held)
        {
            componentDragStarted = true;
            (grabX, grabY) = (-grabY, grabX);
            UpdateDraft(new(CursorX - grabX, CursorY - grabY, (held.Rotation + ComponentPlacement.RotationStep) %
                ComponentPlacement.FullRotation, held.SpanHoles));
            Revision++;
            return;
        }
        if (Project.CanEdit && BoardInteraction.Handle(new(CanvasAction.Rotate), new(CursorX, CursorY))) { Revision++; return; }
        if (Project.InGesture) return;
        Cancel();
        if (Project.SelectedComponent is not { } item || Project.IsComponentLocked(item)) return;
        Project.BeginGesture("Поворот компонента", allowDuringSimulation: true);
        var pose = item.MockupPlacement.Copy(); pose.Rotate();
        TryPlace(item, pose); Project.EndGesture();
    }
    [RelayCommand]
    private void DeleteSelected()
    {
        if (Project.CanEdit && BoardInteraction.Selected && Board is not null) { BoardInteraction.Remove(); return; }
        Cancel();
        if (!Project.Wiring.Handle(new(CanvasAction.Delete), new(CursorX,CursorY))) Project.RemoveSelected();
    }
    [RelayCommand]
    private void ResetView() { Cancel(); Zoom = 1; OffsetX = 16; OffsetY = 12; OnPropertyChanged(nameof(ZoomPercent)); Revision++; }
    private void Cancel()
    {
        componentDragStarted = false;
        ClearPalettePreview();
        if (dragging is null && rotatingKnob is null && draft is null && Preview is null && !panning) { Project.CancelGesture(); return; }
        rotatingKnob?.PotentiometerEditor?.SetAngle(originalKnobAngle);
        if (panning) { OffsetX = oldOffsetX; OffsetY = oldOffsetY; }
        dragging = null; rotatingKnob = null; draft = null; Preview = null; panning = false; Project.CancelGesture(); Revision++;
    }
    internal static LayoutPoint KnobPoint(ComponentViewModel item, double x, double y)
    {
        var pose = item.MockupPlacement; var control = item.Footprint.RotaryControl!;
        var angle = -pose.Rotation * Math.PI / 180;
        var dx = x - pose.X; var dy = y - pose.Y;
        return new(dx * Math.Cos(angle) - dy * Math.Sin(angle) - control.X,
            dx * Math.Sin(angle) + dy * Math.Cos(angle) - control.Y);
    }
    private void TurnKnob()
    {
        if (rotatingKnob is not { } item) return;
        var point = KnobPoint(item, CursorX, CursorY);
        item.PotentiometerEditor?.SetAngle(PotentiometerPosition.FromPointer(point.X, point.Y, item.Model.PotentiometerAngle));
    }
    private void OnProjectChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(Project.SelectedCount)) OnPropertyChanged(nameof(CanFocusSelection));
        if (args.PropertyName == nameof(Project.PaletteLibrary)) OnPropertyChanged(nameof(QuickAccessItems));
        if (args.PropertyName == nameof(Project.Revision)) { Revision++; OnPropertyChanged(nameof(SelectedSpan)); }
        if (args.PropertyName == nameof(Project.CanEdit) && !Project.CanEdit)
        {
            BoardInteraction.ClearSelection();
            CancelNote();
            ClearPalettePreview();
        }
        if (args.PropertyName == nameof(Project.CanEdit)) OnPropertyChanged(nameof(CanAdjustSpan));
        if (args.PropertyName != nameof(Project.SelectedComponent)) return;
        if (selectionId == Project.SelectedComponent?.Model.Id) return;
        selectionId = Project.SelectedComponent?.Model.Id;
        OnPropertyChanged(nameof(SpanOptions)); OnPropertyChanged(nameof(SelectedSpan)); OnPropertyChanged(nameof(CanAdjustSpan));
        OnPropertyChanged(nameof(SpanLabel)); OnPropertyChanged(nameof(SpanUnit));
    }
    private void OnProjectReplaced(object? sender, EventArgs args)
    {
        BoardInteraction.ClearSelection();
        ClearPalettePreview();
        CancelNote();
        ClearNetInspection();
    }

    public void Dispose()
    {
        Project.PropertyChanged -= OnProjectChanged;
        Project.ProjectReplaced -= OnProjectReplaced;
    }
}
