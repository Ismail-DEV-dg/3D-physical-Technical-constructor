using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Scene;
using HelixToolkit.Wpf;

namespace CircuitEditor.App.Controls.ThreeD;

public sealed partial class SceneViewport : HelixViewport3D
{
    private readonly ScenePicking picking;
    private readonly Dictionary<Guid, SceneVisualNode> nodes = [];
    private readonly ModelVisual3D sceneRoot = new();
    private readonly ModelVisual3D shadowRoot = new();
    private readonly GridLinesVisual3D grid = new()
    {
        Width = 240, Length = 240, MajorDistance = 20, MinorDistance = 10,
        Normal = new(0, 0, 1), LengthDirection = new(1, 0, 0), Thickness = .1, Fill = Brushes.SlateGray
    };
    private readonly SceneClick click = new();
    private readonly SceneClick contextClick = new();
    private readonly SceneEditing editing;
    private readonly SceneViewportSimulation playback;
    private readonly SceneHover hover;
    private ThreeDViewModel? workspace;
    private ScenePreparation? preparation;
    private CancellationTokenSource? pending;
    private PreparedScene? applied;
    private SceneBounds bounds;
    internal event EventHandler? SceneApplied;
    private const double MinimumLabelHeight = 8;
    internal bool HasScene => applied is not null && IsVisible;
    private ISceneViewportRegistration? exportTarget;
    private bool initialized;
    private bool labelsReadable = true;
    internal ThreeDViewModel? Workspace => workspace;
    internal IReadOnlyDictionary<Guid, SceneVisualNode> SceneNodes => nodes;

    public SceneViewport()
    {
        picking = new(sceneRoot, nodes);
        playback = new(this);
        RotateGesture = new MouseGesture(MouseAction.RightClick);
        PanGesture = new MouseGesture(MouseAction.MiddleClick);
        RotateGesture2 = new MouseGesture(MouseAction.None);
        PanGesture2 = new MouseGesture(MouseAction.None);
        ZoomGesture = new MouseGesture(MouseAction.None);
        ZoomGesture2 = new MouseGesture(MouseAction.None);
        IsHeadLightEnabled = false;
        ShowCoordinateSystem = false;
        ShowViewCube = false;
        ClipToBounds = true;
        ModelUpDirection = new(0, 0, 1);
        Children.Add(shadowRoot);
        Children.Add(sceneRoot);
        editing = new(this);
        hover = new(this, Find, editing.HoverLabel);
        Loaded += (_, _) => Connect();
        Unloaded += (_, _) => Disconnect();
        IsVisibleChanged += (_, _) => { if (IsVisible) Connect(); else Disconnect(); };
        DataContextChanged += (_, _) => { Disconnect(); Connect(); };
        CameraChanged += (_, _) => { hover.Observe(null); EnsureLabelScale(); };
        SizeChanged += (_, _) => EnsureLabelScale();
        ContextMenuOpening += (_, args) => args.Handled = true;
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (Viewport is not { } viewport) return;
        // The host clips the image. Only deliberate picks should test the 3D triangles.
        viewport.ClipToBounds = false;
        viewport.IsHitTestVisible = false;
    }

    private void Connect()
    {
        if (!IsLoaded || !IsVisible || workspace is not null || DataContext is not ThreeDViewModel vm) return;
        if (TryFindResource(typeof(ISceneMeshFactory)) is not ISceneMeshFactory factory) return;
        preparation ??= new(factory);
        workspace = vm;
        exportTarget = TryFindResource(typeof(ISceneViewportRegistration)) as ISceneViewportRegistration;
        exportTarget?.Attach(this);
        vm.SceneInvalidated += Rebuild;
        vm.CameraRequested += MoveCamera;
        vm.SelectionChanged += SelectionChanged;
        vm.PropertyChanged += LayersChanged;
        vm.EditCancelled += CancelEditing;
        vm.EditPreviewChanged += RefreshEditingPreview;
        vm.FocusSelectionRequested += FocusSelected;
        vm.ZoomRequested += ZoomCamera;
        if (vm.Mockup is { } mockup) mockup.PropertyChanged += MockupChanged;
        if (vm.Simulation is { } sim)
        {
            sim.FrameChanged += playback.QueueFrame;
            sim.PropertyChanged += playback.SimulationChanged;
        }
        vm.SetActive(true);
    }

    private void Disconnect()
    {
        var vm = workspace;
        if (vm is null) return;
        editing.Cancel();
        playback.ReleaseInteraction();
        playback.ClearFrames();
        if (vm.Simulation is { } sim)
        {
            sim.FrameChanged -= playback.QueueFrame;
            sim.PropertyChanged -= playback.SimulationChanged;
        }
        pending?.Cancel();
        pending = null;
        vm.SetActive(false);
        vm.SceneInvalidated -= Rebuild;
        vm.CameraRequested -= MoveCamera;
        vm.SelectionChanged -= SelectionChanged;
        vm.PropertyChanged -= LayersChanged;
        vm.EditCancelled -= CancelEditing;
        vm.EditPreviewChanged -= RefreshEditingPreview;
        vm.FocusSelectionRequested -= FocusSelected;
        vm.ZoomRequested -= ZoomCamera;
        if (vm.Mockup is { } mockup) mockup.PropertyChanged -= MockupChanged;
        exportTarget?.Detach(this);
        exportTarget = null;
        workspace = null;
        click.Cancel();
        hover.Observe(null);
    }

    private void Rebuild(object? sender, EventArgs args)
    {
        if (workspace?.Capture() is { } snapshot) Prepare(snapshot);
    }

    internal async void Prepare(CircuitEditor.Core.History.ProjectSnapshot snapshot)
    {
        if (workspace is not { } vm || preparation is not { } renderer) return;
        pending?.Cancel();
        using CancellationTokenSource request = new();
        pending = request;
        try
        {
            var previous = applied;
            var prepared = await Task.Run(() => renderer.Build(vm.Build(snapshot, request.Token), request.Token, previous), request.Token);
            if (pending != request) return;
            Apply(prepared);
            vm.Notice = "";
            SceneApplied?.Invoke(this, EventArgs.Empty);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception failure) when (failure is not OutOfMemoryException)
        {
            if (pending == request) vm.Notice = $"Не удалось построить 3D-вид. {failure.Message}";
        }
        finally { if (pending == request) pending = null; }
    }

    private void Apply(PreparedScene prepared)
    {
        playback.ClearFrames();
        applied = prepared;
        var remaining = prepared.Nodes.Select(item => item.Node.Id).ToHashSet();
        foreach (var old in nodes.Values.Where(item => !remaining.Contains(item.Node.Id)).ToArray())
            Remove(old);
        if (!ReferenceEquals(sceneRoot.Content, prepared.Lights)) sceneRoot.Content = prepared.Lights;
        bounds = prepared.Bounds;
        UpdateGrid();
        foreach (var item in prepared.Nodes)
        {
            if (nodes.TryGetValue(item.Node.Id, out var previous))
            {
                if (ReferenceEquals(previous.Source, item)) continue;
                Remove(previous);
            }
            SceneVisualNode visual = new(item);
            nodes.Add(item.Node.Id, visual);
            picking.Add(visual);
        }
        UpdateLayers();
        editing.SceneUpdated();
        playback.RefreshNetColors();
        if (!initialized && nodes.Count > 0 && Camera is ProjectionCamera camera)
        {
            SceneCamera.Apply(camera, bounds, SceneCameraView.Initial, Aspect, false);
            initialized = true;
        }
    }

    private void Remove(SceneVisualNode old)
    {
        nodes.Remove(old.Node.Id);
        Attach(old.Body, false);
        Attach(old.Labels, false);
        Attach(old.Outline, false);
        if (old.Shadow is { } shadow) Attach(shadow, false, shadowRoot);
        picking.Remove(old);
    }

    private void MoveCamera(object? sender, SceneCameraView view)
    {
        if (Camera is ProjectionCamera camera) SceneCamera.Apply(camera, bounds, view, Aspect, true);
    }

    private void FocusSelected(object? sender, EventArgs args)
    {
        if (workspace?.SelectedId is { } id && nodes.TryGetValue(id, out var visual) && Camera is ProjectionCamera camera)
            SceneCamera.Apply(camera, visual.Node.Bounds, SceneCameraView.Fit, Aspect, true);
    }

    private void ZoomCamera(object? sender, double factor)
    {
        if (Camera is not ProjectionCamera camera) return;
        var look = camera.LookDirection * factor;
        camera.AnimateTo(camera.Position + camera.LookDirection - look, look, camera.UpDirection, 140);
    }

    private double Aspect => ActualWidth / Math.Max(1, ActualHeight);
    private void SelectionChanged(object? sender, EventArgs args)
    {
        UpdateLayers();
        editing.RefreshAdorners();
    }
    private void LayersChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ThreeDViewModel.ShowGrid)) UpdateGrid();
        if (args.PropertyName is nameof(ThreeDViewModel.ShowBoards) or nameof(ThreeDViewModel.ShowBreadboard)
            or nameof(ThreeDViewModel.ShowLabels) or nameof(ThreeDViewModel.ShowWires))
        {
            UpdateLayers();
            editing.RefreshAdorners();
        }
    }

    private void UpdateGrid()
    {
        if (workspace?.ShowGrid != true)
        {
            Children.Remove(grid);
            return;
        }
        grid.Center = new((bounds.Min.X + bounds.Max.X) / 2, -(bounds.Min.Y + bounds.Max.Y) / 2, -.25);
        if (!Children.Contains(grid)) Children.Insert(0, grid);
    }

    private void UpdateLayers()
    {
        if (workspace is not { } vm) return;
        var selection = vm.SelectedId;
        var selectedParts = vm.Project?.Components.Where(part => part.IsSelected).Select(part => part.Model.Id).ToHashSet();
        foreach (var visual in nodes.Values)
        {
            var show = vm.Layers.Shows(visual.Node.Layer);
            if (visual.Shadow is { } shadow)
                Attach(shadow, show, shadowRoot);
            Attach(visual.Body, show && !editing.ReplacesWire(visual.Node.Id));
            Attach(visual.Labels, show && labelsReadable && vm.Layers.Labels && visual.Labels.Content is not null);
            Attach(visual.Outline, show && visual.Node.Layer != SceneLayer.Wire &&
                (selection == visual.Node.Id || selectedParts?.Contains(visual.Node.Id) == true));
            if (visual.Node.Layer == SceneLayer.Wire)
                visual.SelectWire(selection == visual.Node.Id);
        }
    }

    internal void RefreshWireVisibility(Guid id)
    {
        if (nodes.TryGetValue(id, out var visual))
            Attach(visual.Body, workspace?.ShowWires == true && !editing.ReplacesWire(id));
    }

    private void EnsureLabelScale()
    {
        if (workspace is null || Camera is not PerspectiveCamera camera) return;
        const double labelHeightMm = 4.5;
        var visibleHeight = 2 * camera.LookDirection.Length * Math.Tan(camera.FieldOfView * Math.PI / 360);
        var readable = visibleHeight > 0 && labelHeightMm * ActualWidth / visibleHeight >= MinimumLabelHeight;
        if (readable == labelsReadable) return;
        labelsReadable = readable;
        UpdateLayers();
    }

    internal string? ExportWithoutShadows(Func<string?> export)
    {
        Children.Remove(shadowRoot);
        var hasGrid = Children.Remove(grid);
        try { return editing.WithoutPreview(export, hideNotes: true); }
        finally
        {
            if (hasGrid) Children.Insert(0, grid);
            Children.Insert(hasGrid ? 1 : 0, shadowRoot);
        }
    }

    internal string? ExportWithoutPreview(Func<string?> export) => editing.WithoutPreview(export, hideNotes: false);

    private void Attach(ModelVisual3D visual, bool visible, ModelVisual3D? root = null)
    {
        root ??= sceneRoot;
        var attached = ReferenceEquals(System.Windows.Media.VisualTreeHelper.GetParent(visual), root);
        if (visible == attached) return;
        if (visible) root.Children.Add(visual);
        else root.Children.Remove(visual);
    }

    internal SceneNode? Find(Point at) => Viewport is { } viewport ? picking.Find(viewport, at) : null;
    private void CancelEditing(object? sender, EventArgs args) => editing.Cancel();
    private void RefreshEditingPreview(object? sender, EventArgs args) => editing.RefreshAdorners();
    private void MockupChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(BreadboardViewModel.ShowNetColors)) playback.RefreshNetColors();
    }
}
