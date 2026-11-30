using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Placement;
using CircuitEditor.Infrastructure.Repositories;

namespace CircuitEditor.Tests;

public sealed class MockupViewModelTests
{
    public static IEnumerable<object[]> StockParts() =>
        new JsonComponentLibraryRepository().Load().Components.Select(part => new object[] { part.Id });

    [Theory]
    [MemberData(nameof(StockParts))]
    public void ClickingAnOffGridPartSelectsItWithoutMovingIt(string id)
    {
        using var shared = TestProjectFactory.Create();
        using var mockup = TestProjectFactory.Mockup(shared);
        mockup.Zoom = 3;
        var item = shared.Add(shared.Library.Single(part => part.Id == id))!;
        var pose = new ComponentPlacement(160.21, 100.37);
        shared.Model.MockupLayout.Set(item.Model.Id, pose);
        shared.Refresh();
        shared.MarkSaved();
        shared.Select(null);

        var bounds = ContactGeometry.Bounds(item.Footprint, pose, PhysicalSettings.FreeGridMm);
        var x = mockup.OffsetX + PhysicalSettings.ToPixels(pose.X + bounds.X) * mockup.Zoom;
        var y = mockup.OffsetY + PhysicalSettings.ToPixels(pose.Y + bounds.Y) * mockup.Zoom;
        mockup.InputCommand.Execute(new(CanvasAction.Down, x, y, WindowPointer: new LayoutPoint(300, 200)));
        // The toolbar can shift the canvas under the pointer during selection.
        mockup.InputCommand.Execute(new(CanvasAction.Move, x + 2, y - 30, WindowPointer: new LayoutPoint(302, 202)));
        mockup.InputCommand.Execute(new(CanvasAction.Up, x + 2, y - 30, WindowPointer: new LayoutPoint(302, 202)));

        Assert.Same(item, shared.SelectedComponent);
        Assert.Equal(pose.X, item.MockupPlacement.X);
        Assert.Equal(pose.Y, item.MockupPlacement.Y);
        Assert.False(shared.IsDirty);
    }

    [Fact]
    public void ClickingTheBoardEdgeDoesNotSnapTheBoard()
    {
        using var shared = TestProjectFactory.Create();
        using var mockup = TestProjectFactory.Mockup(shared);
        var board = mockup.Board!;
        var x = mockup.OffsetX + PhysicalSettings.ToPixels(board.X + .5);
        var y = mockup.OffsetY + PhysicalSettings.ToPixels(board.Y + .5);
        mockup.InputCommand.Execute(new(CanvasAction.Down, x, y));
        mockup.InputCommand.Execute(new(CanvasAction.Move, x + 2, y + 2));
        mockup.InputCommand.Execute(new(CanvasAction.Up, x + 2, y + 2));
        Assert.Equal(board, mockup.Board);
        Assert.False(shared.IsDirty);
    }

    [Fact]
    public void BothViewsShareSelectionButMovingSymbolKeepsPhysicalInsertion()
    {
        using var shared = TestProjectFactory.Create();
        using var mockup = TestProjectFactory.Mockup(shared);
        using var schematic = new CircuitEditor.App.ViewModels.SchematicViewModel(shared);
        var item = schematic.AddComponent(shared.Library.Single(item => item.Id == "resistor"), 100, 100);
        Assert.Same(item, mockup.Project.SelectedComponent);
        var board = mockup.Board!;
        var hole = board.Definition.Holes.Single(hole => hole.Id == "left/A/01");
        Assert.True(mockup.TryPlace(item, new ComponentPlacement(board.X + hole.Position.X, board.Y + hole.Position.Y, 90, 4)));
        var before = item.MockupPlacement.Copy();
        item.SchematicPlacement.MoveTo(800, 500);
        shared.Refresh();
        Assert.Equal(before.X, item.MockupPlacement.X);
        Assert.Equal(before.Y, item.MockupPlacement.Y);
        Assert.Equal(2, shared.Model.Bindings.Count);
        Assert.Same(item, schematic.SelectedComponent);
        Assert.Single(shared.Model.Circuit.Components);
    }

    [Fact]
    public void ChangingSpanUpdatesBothPhysicalLeadsAndOccupiedHolesOrRollsBack()
    {
        using var shared = TestProjectFactory.Create();
        using var mockup = TestProjectFactory.Mockup(shared);
        var item = shared.Add(shared.Library.Single(item => item.Id == "resistor"))!;
        var board = mockup.Board!;
        var hole = board.Definition.Holes.Single(hole => hole.Id == "left/A/01");
        Assert.True(mockup.TryPlace(item, new ComponentPlacement(board.X + hole.Position.X, board.Y + hole.Position.Y, 90, 4)));
        mockup.SelectedSpan = 8;
        Assert.Equal(8, item.MockupPlacement.SpanHoles);
        Assert.Contains(shared.Model.Bindings, binding => binding.HoleId == "left/A/09");
        var second = ContactGeometry.World(item.Footprint, item.Footprint.Contacts[1], item.MockupPlacement, board.Definition.HolePitch);
        Assert.Equal(board.Y + hole.Position.Y + 8 * board.Definition.HolePitch, second.Y, 8);
        var pose = item.MockupPlacement.Copy();
        mockup.SelectedSpan = 13;
        Assert.Equal(pose.SpanHoles, item.MockupPlacement.SpanHoles);
        Assert.False(mockup.TryPlace(item, new ComponentPlacement(pose.X, pose.Y, 90, 13)));
        Assert.Equal(pose.SpanHoles, item.MockupPlacement.SpanHoles);
    }

    [Theory]
    [InlineData("220 Ω", "#D32F2F", "#D32F2F", "#704020")]
    [InlineData("4.7 kΩ", "#F7D12E", "#843DB0", "#D32F2F")]
    [InlineData("10 kΩ", "#704020", "#171717", "#F27822")]
    public void ResistorBodyBandsFollowNominal(string value, string first, string second, string multiplier)
    {
        var bands = ResistorMarking.GetBands(value);
        Assert.Equal(4, bands.Count);
        Assert.Equal(first, bands[0]); Assert.Equal(second, bands[1]); Assert.Equal(multiplier, bands[2]);
    }
}
