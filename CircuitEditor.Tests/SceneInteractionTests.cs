using CircuitEditor.App.Controls;
using CircuitEditor.App.Controls.ThreeD;
using CircuitEditor.App.Interaction;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Breadboards;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Scene;
using CircuitEditor.Core.Wiring;
using System.Windows.Media.Media3D;
using System.Windows;
using System.Windows.Controls;
using HelixToolkit.Wpf;

namespace CircuitEditor.Tests;

public sealed class SceneInteractionTests
{
    [Fact]
    public void RightDragSwitchesToPanAndBackWithoutJumpingOrOpeningAMenu()
    {
        SceneNavigationGesture gesture = new();
        gesture.Begin(new(10, 10), bothButtons: false);
        Assert.False(gesture.Panning);
        Assert.Equal(default, gesture.Move(new(11, 11)));
        Assert.Equal(new Vector(10, 0), gesture.Move(new(20, 10)));
        gesture.SetPan(true, new(32, 11));
        Assert.True(gesture.Panning);
        Assert.Equal(new Vector(0, 7), gesture.Move(new(32, 18)));
        gesture.SetPan(false, new(33, 19));
        Assert.Equal(new Vector(3, -2), gesture.Move(new(36, 17)));
        Assert.False(gesture.End(new(36, 17)));
        gesture.Begin(new(10, 10), bothButtons: true);
        Assert.False(gesture.End(new(10, 10)));
        gesture.Begin(new(10, 10), bothButtons: false);
        Assert.True(gesture.End(new(11, 11)));
    }

    [Fact]
    public void PanFollowsMouseInBothAxesAndLeavesCameraOrientationUnchanged()
    {
        StaRunner.Run(() =>
        {
            var camera = new PerspectiveCamera
            {
                Position = new(0, -90, 75), LookDirection = new(0, 90, -75), UpDirection = new(0, 0, 1), FieldOfView = 45
            };
            var view = new Viewport3D { Camera = camera };
            view.Measure(new Size(900, 600));
            view.Arrange(new Rect(0, 0, 900, 600));
            var anchor = new Point3D(35, 5, 4);
            var before = Viewport3DHelper.Point3DtoPoint2D(view, anchor);
            var direction = camera.LookDirection;
            var up = camera.UpDirection;
            SceneCamera.Pan(camera, new Vector(-80, 57), view.ActualWidth, anchor);
            var after = Viewport3DHelper.Point3DtoPoint2D(view, anchor);
            Assert.Equal(before.X - 80, after.X, 7);
            Assert.Equal(before.Y + 57, after.Y, 7);
            Assert.Equal(direction, camera.LookDirection);
            Assert.Equal(up, camera.UpDirection);
            SceneCamera.Orbit(camera, anchor, new Vector(50, -20));
            var rotated = Viewport3DHelper.Point3DtoPoint2D(view, anchor);
            Assert.Equal(after.X, rotated.X, 7);
            Assert.Equal(after.Y, rotated.Y, 7);
        });
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZoomKeepsAnOffCenterPartUnderTheCursor(bool orthographic)
    {
        StaRunner.Run(() =>
        {
            ProjectionCamera camera = orthographic ? new OrthographicCamera { Width = 160 } :
                new PerspectiveCamera { FieldOfView = 45 };
            camera.Position = new(0, -90, 75);
            camera.LookDirection = new(0, 90, -75);
            camera.UpDirection = new(0, 0, 1);
            var view = new Viewport3D { Camera = camera };
            view.Measure(new Size(900, 600));
            view.Arrange(new Rect(0, 0, 900, 600));
            var arduino = new Point3D(44, 12, 5);
            var before = Viewport3DHelper.Point3DtoPoint2D(view, arduino);
            Assert.True(Math.Abs(before.X - 450) > 100);
            var distance = (arduino - camera.Position).Length;

            SceneCamera.Zoom(camera, arduino, .65);
            var after = Viewport3DHelper.Point3DtoPoint2D(view, arduino);
            Assert.Equal(before.X, after.X, 7);
            Assert.Equal(before.Y, after.Y, 7);
            if (orthographic)
                Assert.Equal(104d, ((OrthographicCamera)camera).Width, 7);
            else
                Assert.Equal(distance * .65, (arduino - camera.Position).Length, 7);
        });
    }

    [Fact]
    public void PerspectiveZoomStopsBeforeCrossingTheFocusedSurface()
    {
        StaRunner.Run(() =>
        {
            var camera = new PerspectiveCamera { Position = new(0, 0, 8), LookDirection = new(0, 0, -8) };
            SceneCamera.Zoom(camera, new Point3D(2, 3, 0), .001);
            Assert.Equal(3d, camera.Position.Z, 7);
            Assert.Equal(new Vector3D(0, 0, -3), camera.LookDirection);
        });
    }

    [Fact]
    public void ZoomCanApproachAnotherPartAfterReachingThePreviousZoomLimit()
    {
        StaRunner.Run(() =>
        {
            var camera = new PerspectiveCamera { Position = new(0, 0, 3), LookDirection = new(0, 0, -3) };
            SceneCamera.Zoom(camera, new Point3D(5, -7, -17), .5);
            Assert.Equal(new Point3D(2.5, -3.5, -7), camera.Position);
            Assert.Equal(new Vector3D(0, 0, -3), camera.LookDirection);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WheelInputReachesTheCameraDuringRotationAndPan(bool bothButtons)
    {
        StaRunner.Run(() =>
        {
            var camera = new PerspectiveCamera
            {
                Position = new(0, 0, 40), LookDirection = new(0, 0, -40), UpDirection = new(0, 1, 0)
            };
            var viewport = new SceneViewport { Camera = camera };
            viewport.BeginCameraNavigation(new Point(0, 0), bothButtons);
            viewport.WheelZoom(new Point(0, 0), 120);
            Assert.True(camera.LookDirection.Length < 40);
        });
    }

    [Fact]
    public void PerspectiveZoomCanReturnFromTheSceneZoomOutLimit()
    {
        StaRunner.Run(() =>
        {
            var bounds = new SceneBounds(new(-20, -20, 0), new(50, 20, 6));
            var camera = new PerspectiveCamera
            {
                Position = new(0, 0, 40), LookDirection = new(0, 0, -40), UpDirection = new(0, 1, 0),
                FarPlaneDistance = 100_000
            };
            var anchor = new Point3D(0, 0, 0);
            var limit = SceneCamera.ZoomLimit(camera, bounds, 1.5);
            Assert.InRange(limit, 400, 700);
            SceneCamera.Zoom(camera, anchor, 50, limit);
            Assert.Equal(limit, camera.Position.Z, 7);
            SceneCamera.Zoom(camera, anchor, .82, limit);
            Assert.Equal(limit * .82, camera.Position.Z, 7);
            camera.Position = new(9000, 6000, 10000);
            Assert.True(SceneCamera.RecoverDistantView(camera, bounds, 1.5, limit));
            Assert.InRange(camera.LookDirection.Length, 6, limit);
            Assert.Equal(new Point3D(15, 0, 3), camera.Position + camera.LookDirection);
        });
    }
    [Fact]
    public void WirePlanePreservesPointerMovementAndRejectsGrazingRays()
    {
        var plane = 5d;
        var initial = SceneEditPicking.IntersectWirePlane(new(20, -8, 50), new(0, 0, -1), plane);
        var movedUp = SceneEditPicking.IntersectWirePlane(new(20, -5, 50), new(0, 0, -1), plane);
        Assert.Equal(new LayoutPoint(20, 8), initial);
        Assert.Equal(new LayoutPoint(20, 5), movedUp);
        Assert.Null(SceneEditPicking.IntersectWirePlane(new(20, -8, 50), new(1, 0, -.001), plane));
        Assert.Null(SceneEditPicking.IntersectWirePlane(new(20, -8, 50), new(0, 0, 1), plane));
    }

    [Fact]
    public void HoveredContactsDistinguishGroundPowerAndBoardHoles()
    {
        using var design = new ElectricalTestCircuit();
        var mockup = design.Environment.Mockup;
        var uno = design.Add("arduino-uno");
        var ground = PhysicalPinToolTips.Describe(mockup, WireEndpoint.Contact(uno.Model.Id, "GND"), detailed: false);
        var power = PhysicalPinToolTips.Describe(mockup, WireEndpoint.Contact(uno.Model.Id, "5V"), detailed: false);
        Assert.Contains("GND — земля", ground);
        Assert.Contains("5V — контакт питания", power);

        var board = mockup.Board!;
        var hole = PhysicalPinToolTips.Describe(mockup, WireEndpoint.Hole(board.Id, "right/J/20"), detailed: true);
        Assert.Contains("J20 · монтажное отверстие", hole);
        Assert.Contains("Электрическая группа:", hole);
    }

    [Fact]
    public void ContactHoverRejectsCoveredPinsAndAllowsTheLipOfASocket()
    {
        var contact = new Point3D(4, 6, 2);
        var downward = new Vector3D(0, 0, -40);
        Assert.False(SceneEditing.ContactIsOccluded(contact, new(4, 6, 2.4), downward));
        Assert.True(SceneEditing.ContactIsOccluded(contact, new(4, 6, 4), downward));
        Assert.True(SceneEditing.ContactIsOccluded(contact, new(4, 6, 0), -downward));
    }

    [Fact]
    public void SpatialRulerReportsDistanceWhileMovingAndKeepsItAfterSecondClick()
    {
        using var environment = new Stage4TestEnvironment();
        var layout = environment.Mockup;
        var workspace = new ThreeDViewModel(environment.Project, mockup: layout);
        layout.ToggleRulerCommand.Execute(null);
        workspace.Route(CanvasAction.Down, new(15, 20));
        workspace.Route(CanvasAction.Move, new(18, 24));
        Assert.Equal("Линейка · 5 мм", layout.RulerReadout);
        workspace.Route(CanvasAction.Down, new(18, 24));
        workspace.Route(CanvasAction.Move, new(80, 90));
        Assert.Equal("Линейка · 5 мм", layout.RulerReadout);
        layout.ToggleRulerCommand.Execute(null);
        Assert.Empty(layout.RulerReadout);
    }

    [Theory]
    [InlineData(NoteResizeHandle.Right)]
    [InlineData(NoteResizeHandle.Corner)]
    public void SpatialNoteHandlesResizeWithoutMovingTheAnchor(NoteResizeHandle handle)
    {
        using var environment = new Stage4TestEnvironment();
        var layout = environment.Mockup;
        var project = environment.Project;
        var workspace = new ThreeDViewModel(project, mockup: layout);
        layout.BeginNoteCommand.Execute(null);
        workspace.Route(CanvasAction.Up, new(12, 15));
        layout.NoteText = "Плата";
        layout.SaveNoteCommand.Execute(null);
        var note = Assert.Single(project.Model.MockupNotes);
        workspace.Route(CanvasAction.Down, new(20, 17), noteTarget: note, noteHandle: handle);
        workspace.Route(CanvasAction.Move, new(29, 21));
        Assert.Same(note, Assert.Single(project.Model.MockupNotes));
        Assert.NotEqual(note, layout.DisplayNote(note));
        workspace.Route(CanvasAction.Up, new(29, 21));
        var resized = Assert.Single(project.Model.MockupNotes);
        Assert.Equal((note.X, note.Y, note.Color, note.Text), (resized.X, resized.Y, resized.Color, resized.Text));
        if (handle == NoteResizeHandle.Right)
        {
            Assert.True(resized.WidthScale > note.WidthScale);
            Assert.Equal(note.FontSize, resized.FontSize);
        }
        else Assert.True(resized.FontSize > note.FontSize);
        project.UndoCommand.Execute(null);
        Assert.Equal(note, Assert.Single(project.Model.MockupNotes));
    }

    [Fact]
    public void DoubleClickOnSpatialNoteDoesNotStartResizingIt()
    {
        using var environment = new Stage4TestEnvironment();
        var layout = environment.Mockup;
        var note = new Core.Models.MockupNote(12, 15, "Плата");
        environment.Project.Model.SetMockupNotes([note]);
        var workspace = new ThreeDViewModel(environment.Project, mockup: layout);
        workspace.Route(CanvasAction.Down, new(14, 16), noteTarget: note);
        workspace.Route(CanvasAction.Up, new(14, 16));
        workspace.Route(CanvasAction.Down, new(20, 17), noteTarget: note, noteHandle: NoteResizeHandle.Corner, doubleClick: true);
        workspace.Route(CanvasAction.Move, new(24, 22));
        workspace.Route(CanvasAction.Up, new(24, 22));
        Assert.Same(note, Assert.Single(environment.Project.Model.MockupNotes));
        Assert.Same(note, layout.SelectedNote);
        Assert.False(layout.IsEditingNote);
    }

    [Fact]
    public void SpatialNoteDragCannotAppendACopyWhenTheOriginalWasReplaced()
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var note = new Core.Models.MockupNote(12, 15, "Плата");
        project.Model.SetMockupNotes([note]);
        var workspace = new ThreeDViewModel(project, mockup: environment.Mockup);
        workspace.Route(CanvasAction.Down, new(14, 16), noteTarget: note);
        workspace.Route(CanvasAction.Move, new(20, 24));
        var replacement = new Core.Models.MockupNote(12, 15, "Плата");
        project.Model.SetMockupNotes([replacement]);
        workspace.Route(CanvasAction.Up, new(20, 24));
        Assert.Same(replacement, Assert.Single(project.Model.MockupNotes));
    }
    [Fact]
    public void SpatialDropAndMoveUseTheSharedLayoutAndUndoHistory()
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var layout = environment.Mockup;
        var board = layout.Board!;
        var hole = board.Definition.Holes.First(item => item.Id == "left/A/04");
        var target = BreadboardGeometry.World(board, hole.Position);
        var workspace = new ThreeDViewModel(project, mockup: layout);
        workspace.Route(CanvasAction.DropPreview, target, definitionId: "resistor", rotation: 90);
        Assert.True(layout.PalettePreview?.Insertion?.Success);
        workspace.Route(CanvasAction.Drop, target, definitionId: "resistor", rotation: 90);
        var part = Assert.Single(project.Components);
        Assert.Equal(2, project.Model.Bindings.Count);
        var builder = new SceneBuilder(new Infrastructure.Repositories.JsonSceneCatalogRepository());
        var node = builder.Build(project.Model).Nodes.Single(item => item.Id == part.Model.Id);
        Assert.True(workspace.MovePart(node, new LayoutPoint(-50, 0), 0));
        Assert.Empty(project.Model.Bindings);
        project.UndoCommand.Execute(null);
        Assert.Equal(2, project.Model.Bindings.Count);
    }

    [Fact]
    public void HiddenWorkspaceDoesNotRequestBuildsOrCaptureTheProject()
    {
        using var environment = new Stage4TestEnvironment();
        var workspace = new App.ViewModels.ThreeDViewModel(environment.Project);
        var invalidations = 0;
        workspace.SceneInvalidated += (_, _) => invalidations++;
        Assert.Null(workspace.Capture());
        workspace.SetActive(true);
        Assert.Equal(1, invalidations);
        Assert.NotNull(workspace.Capture());
        workspace.SetActive(false);
        environment.Project.ReplaceProject(BreadboardTestData.Create());
        Assert.Equal(1, invalidations);
        Assert.Null(workspace.Capture());
    }

    [Fact]
    public void DragThatReturnsToMouseDownPointDoesNotSelect()
    {
        var click = new SceneClick();
        click.Begin(10, 5);
        click.Move(18, 5);
        Assert.False(click.Release(10, 5));
        click.Begin(10, 5);
        Assert.True(click.Release(12, 4));
    }

[Fact]
    public void PickingUsesVisualIdentityAndCanForgetDetachedObjects()
    {
        ScenePickIndex<object> index = new();
        var visual = new object();
        var id = Guid.NewGuid();
        index.Set(visual, id);
        Assert.Equal(id, index.Find(visual));
        Assert.Null(index.Find(new object()));
        index.Remove(visual);
        Assert.Null(index.Find(visual));
    }

    [Fact]
    public void LayerFilterLeavesOrdinaryComponentsVisible()
    {
        var visibility = new SceneLayerVisibility(false, true, false, true);
        Assert.False(visibility.Shows(SceneLayer.Wire));
        Assert.False(visibility.Shows(SceneLayer.Board));
        Assert.True(visibility.Shows(SceneLayer.Breadboard));
        Assert.True(visibility.Shows(SceneLayer.Label));
        Assert.True(visibility.Shows(SceneLayer.Component));
    }
}
