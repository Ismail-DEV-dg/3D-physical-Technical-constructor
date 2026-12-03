using CircuitEditor.App.Controls.ThreeD;
using CircuitEditor.App.Interaction;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Breadboards;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Scene;
using System.Windows.Media.Media3D;

namespace CircuitEditor.Tests;

public sealed class SceneInteractionTests
{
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
