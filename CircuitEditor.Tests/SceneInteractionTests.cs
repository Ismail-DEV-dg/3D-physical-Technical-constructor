using CircuitEditor.App.Controls.ThreeD;
using CircuitEditor.App.Interaction;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Breadboards;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Scene;
using System.Windows.Media.Media3D;
using System.Windows;
using System.Windows.Controls;
using HelixToolkit.Wpf;

namespace CircuitEditor.Tests;

public sealed class SceneInteractionTests
{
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
