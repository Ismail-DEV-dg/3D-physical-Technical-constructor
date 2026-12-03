using CircuitEditor.App.Interaction;
using CircuitEditor.Core.History;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Wiring;
namespace CircuitEditor.Tests;
public sealed class WireEditingTests
{
    [Fact]
    public void ShortJumperOnUnoCanBeSelectedRecoloredAndDeleted()
    {
        using var design = new ElectricalTestCircuit();
        var board = design.Add("arduino-uno");
        var layout = design.Environment.Mockup;
        design.Wire(board, "D0", board, "D1");
        design.Project.Refresh();
        var wire = Assert.Single(design.Project.Model.Circuit.Wires);
        var ends = design.Project.Wiring.Points(wire);
        var x = layout.OffsetX + PhysicalSettings.ToPixels((ends[0].X + ends[1].X) / 2) * layout.Zoom;
        var y = layout.OffsetY + PhysicalSettings.ToPixels((ends[0].Y + ends[1].Y) / 2) * layout.Zoom;
        layout.InputCommand.Execute(new(CanvasAction.Down, x, y));
        layout.InputCommand.Execute(new(CanvasAction.Up, x, y));
        Assert.Null(design.Project.SelectedComponent);
        Assert.Equal(wire.Id, design.Project.Wiring.Selected?.Id);
        var (palette, _, _) = layout.ContextAt(x, y);
        Assert.NotSame(design.Project.Wiring.ColorPicker, palette);
        palette!.IsOpen = true;
        design.Project.Select(board);
        palette.Hue = 120;
        palette.Saturation = 1;
        palette.Brightness = 1;
        palette.ApplyCommand.Execute(null);
        Assert.Equal("#00FF00", Assert.Single(design.Project.Model.Circuit.Wires).Color);
        Assert.Equal(WirePalette.Colors[0], design.Project.Wiring.ColorPicker.CurrentColor);
        layout.InputCommand.Execute(new(CanvasAction.Down, x, y));
        layout.InputCommand.Execute(new(CanvasAction.Up, x, y));
        layout.InputCommand.Execute(new(CanvasAction.Delete));
        Assert.Empty(design.Project.Model.Circuit.Wires);
        Assert.Single(design.Project.Components);
    }

    [Fact]
    public void ToolbarColorOnlyAffectsNewWiresAndCoveredHolesStillStartConnections()
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var editor = project.Wiring;
        var board = environment.Mockup.Board!;
        WireEndpoint Hole(string name) => WireEndpoint.Hole(board.Id, name);
        LayoutPoint Point(WireEndpoint pin) => WireGeometry.Resolve(project.Model, pin)!.Value;
        var original = new Wire(Hole("left/A/05"), Hole("right/J/05"), isStraight: true);
        project.Model.Circuit.PutWire(original);
        project.Refresh();
        editor.IsWiring = true;
        editor.SelectForInspection(original.Id);
        editor.ColorPicker.IsOpen = true;
        editor.ColorPicker.Hue = 240;
        editor.ColorPicker.Saturation = 1;
        editor.ColorPicker.Brightness = 1;
        editor.ColorPicker.ApplyCommand.Execute(null);
        Assert.Equal(original.Color, editor.Selected?.Color);

        var covered = Hole("right/F/05");
        Assert.Contains(original, editor.Hits(Point(covered)));
        Assert.True(editor.Handle(new(CanvasAction.Down), Point(covered)));
        Assert.Equal(covered, editor.PreviewStart);
        Assert.True(editor.Handle(new(CanvasAction.Down), Point(Hole("right/F/06"))));
        Assert.Equal("#0000FF", editor.Selected?.Color);

        editor.SelectForInspection(original.Id);
        Assert.True(editor.Handle(new(CanvasAction.Down), Point(original.Start)));
        Assert.True(editor.Handle(new(CanvasAction.Up), Point(original.Start)));
        Assert.Equal(original.Start, editor.PreviewStart);
        Assert.Equal(original.Color, project.Model.Circuit.Wires.Single(wire => wire.Id == original.Id).Color);
    }

    [Fact]
    public void ContextPaletteChangesOnlyTheLedOnWhichItWasOpened()
    {
        using var design = new ElectricalTestCircuit();
        var first = design.Add("led");
        var second = design.Add("led");
        var resistor = design.Add("resistor");
        var palette = design.Project.ColorForLed(first.Model.Id);
        palette.IsOpen = true;
        design.Project.Select(second);
        palette.Hue = 120;
        palette.Saturation = 1;
        palette.Brightness = 1;
        palette.ApplyCommand.Execute(null);
        Assert.Equal("#00FF00", first.Model.Color);
        Assert.NotEqual("#00FF00", second.Model.Color);
        Assert.False(resistor.ShowsColor);
    }
    [Fact]
    public void OverlappingWiresCanBeEditedIndividuallyAndTheirSharedContactCanBeReused()
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var editor = project.Wiring;
        var board = environment.Mockup.Board!;
        var shared = WireEndpoint.Hole(board.Id, "left/A/01");
        var first = new Wire(shared, WireEndpoint.Hole(board.Id, "left/A/06"), isStraight: true);
        var second = new Wire(shared, WireEndpoint.Hole(board.Id, "left/A/10"), isStraight: true);
        project.Model.Circuit.PutWire(first);
        project.Model.Circuit.PutWire(second);
        project.Refresh();
        project.History.Clear();

        var overlap = editor.Points(first)[0] with { Y = editor.Points(first)[0].Y + 5 };
        Assert.Equal(new[] { second.Id, first.Id }, editor.Hits(overlap).Select(wire => wire.Id));
        editor.SelectForInspection(first.Id);
        Assert.True(editor.SelectAt(overlap));
        Assert.Equal(first.Id, editor.Selected?.Id);
        Assert.True(editor.BeginSpatialWireEdit(first.Id, null, overlap));
        var bend = overlap with { X = overlap.X - 7 };
        editor.UpdateSpatialWireEdit(bend, null);
        Assert.True(editor.FinishSpatialWireEdit());
        Assert.Equal(bend, Assert.Single(editor.Selected!.ControlPoints));
        Assert.Empty(project.Model.Circuit.Wires.Single(wire => wire.Id == second.Id).ControlPoints);
        project.UndoCommand.Execute(null);
        Assert.All(project.Model.Circuit.Wires, wire => Assert.Empty(wire.ControlPoints));

        var end = WireEndpoint.Hole(board.Id, "left/B/12");
        Assert.True(editor.PickContact(shared, WireGeometry.Resolve(project.Model, shared)!.Value));
        Assert.True(editor.PickContact(end, WireGeometry.Resolve(project.Model, end)!.Value));
        Assert.Equal(3, project.Model.Circuit.Wires.Count(wire => wire.Start == shared));
    }

    [Fact]
    public void SpatialRouteKeepsBendsAndReconnectsAnExactContact()
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var editor = project.Wiring;
        var board = environment.Mockup.Board!;
        WireEndpoint Hole(string id) => WireEndpoint.Hole(board.Id, id);
        LayoutPoint Position(WireEndpoint endpoint) => WireGeometry.Resolve(project.Model, endpoint)!.Value;
        var start = Hole("left/A/01");
        var firstEnd = Hole("right/F/10");
        var finalEnd = Hole("right/F/11");
        editor.IsStraight = true;
        Assert.True(editor.PickContact(start, Position(start)));
        var corner = new LayoutPoint(Position(firstEnd).X, Position(start).Y);
        Assert.Equal(corner, editor.ExtendRoute(corner with { Y = corner.Y + .3 }, addPoint: true));
        Assert.True(editor.PickContact(firstEnd, Position(firstEnd)));
        var wire = Assert.Single(project.Model.Circuit.Wires);
        Assert.Equal(corner, Assert.Single(wire.ControlPoints));
        Assert.True(editor.BeginSpatialWireEdit(wire.Id, 2, Position(firstEnd)));
        editor.UpdateSpatialWireEdit(Position(firstEnd), finalEnd);
        Assert.True(editor.FinishSpatialWireEdit());
        Assert.Equal(finalEnd, Assert.Single(project.Model.Circuit.Wires).End);
        project.UndoCommand.Execute(null);
        Assert.Equal(firstEnd, Assert.Single(project.Model.Circuit.Wires).End);
    }

    [Fact]
    public void SpatialDragEditsThePickedSpanAndDoesNotRewriteTheProjectUntilRelease()
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var editor = project.Wiring;
        var board = environment.Mockup.Board!;
        var start = WireEndpoint.Hole(board.Id, "left/A/01");
        var end = WireEndpoint.Hole(board.Id, "right/F/12");
        var existing = new[] { new LayoutPoint(70, 15), new LayoutPoint(120, 19) };
        var wire = new Wire(start, end, controlPoints: existing);
        project.Model.Circuit.PutWire(wire);
        project.Refresh();
        project.History.Clear();

        Assert.True(editor.BeginSpatialWireEdit(wire.Id, null, new(90, 19), span: 1));
        var bend = new LayoutPoint(93, 34);
        editor.UpdateSpatialWireEdit(bend, null);
        Assert.Equal(new[] { existing[0], bend, existing[1] }, editor.SpatialDraft!.ControlPoints);
        Assert.Same(wire, Assert.Single(project.Model.Circuit.Wires));
        Assert.True(editor.FinishSpatialWireEdit());
        Assert.Equal(bend, Assert.Single(project.Model.Circuit.Wires).ControlPoints[1]);
        Assert.Equal(1, project.History.Count);

        Assert.True(editor.BeginSpatialWireEdit(wire.Id, 0, default));
        editor.UpdateSpatialWireEdit(null, null);
        Assert.False(editor.FinishSpatialWireEdit());
        Assert.Equal(start, Assert.Single(project.Model.Circuit.Wires).Start);
        Assert.Equal(1, project.History.Count);
    }

    [Fact]
    public void SpatialStraightConnectionCommitsThePreviewedRightAngle()
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var editor = project.Wiring;
        var board = environment.Mockup.Board!;
        var start = WireEndpoint.Hole(board.Id, "left/A/01");
        var end = WireEndpoint.Hole(board.Id, "right/F/12");
        var a = WireGeometry.Resolve(project.Model, start)!.Value;
        var b = WireGeometry.Resolve(project.Model, end)!.Value;
        editor.IsStraight = true;
        Assert.True(editor.PickContact(start, a, orthogonal: true));
        var preview = Assert.Single(editor.SpatialRouteTo(b));
        Assert.True(editor.PickContact(end, b, orthogonal: true));
        var wire = Assert.Single(project.Model.Circuit.Wires);
        Assert.True(wire.IsStraight);
        Assert.Equal(preview, Assert.Single(wire.ControlPoints));
        Assert.True(preview == new LayoutPoint(a.X, b.Y) || preview == new LayoutPoint(b.X, a.Y));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DraggingStraightWireBendSnapsToAdjacentSegments(bool existingBend)
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var editor = project.Wiring;
        var board = environment.Mockup.Board!;
        var start = WireEndpoint.Hole(board.Id, "left/A/01");
        var end = WireEndpoint.Hole(board.Id, "right/J/10");
        var a = WireGeometry.Resolve(project.Model, start)!.Value;
        var b = WireGeometry.Resolve(project.Model, end)!.Value;
        var middle = new LayoutPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        var wire = new Wire(start, end, controlPoints: existingBend ? [middle] : [], isStraight: true);
        project.Model.Circuit.PutWire(wire);
        project.Refresh();
        editor.SelectForInspection(wire.Id);

        var corner = new LayoutPoint(b.X, a.Y);
        var pointer = new LayoutPoint(corner.X - .3, corner.Y + .4);
        Assert.True(editor.Handle(new(CanvasAction.Down), middle));
        Assert.True(editor.Handle(new(CanvasAction.Move), pointer));
        Assert.Equal((corner, true, true), editor.DragAlignment);
        Assert.True(editor.Handle(new(CanvasAction.Up), pointer));
        Assert.Null(editor.DragAlignment);
        Assert.Equal(corner, Assert.Single(editor.Selected!.ControlPoints));
        project.UndoCommand.Execute(null);
        Assert.Equal(wire.ControlPoints.ToArray(), Assert.Single(project.Model.Circuit.Wires).ControlPoints.ToArray());
    }

    [Fact]
    public void StraightGuideKeepsOnlyTheManuallyPlacedBends()
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var editor = project.Wiring;
        var board = environment.Mockup.Board!;
        var origin = WireEndpoint.Hole(board.Id, "left/A/01");
        var destination = WireEndpoint.Hole(board.Id, "right/J/10");
        var a = WireGeometry.Resolve(project.Model, origin)!.Value;
        var b = WireGeometry.Resolve(project.Model, destination)!.Value;
        var pointer = b with { X = b.X + .2 };
        editor.IsWiring = true;
        editor.IsStraight = true;
        editor.Handle(new(CanvasAction.Down), a);

        var x = board.X - 8;
        var firstBend = new LayoutPoint(x, a.Y);
        var secondBend = new LayoutPoint(x, b.Y);
        var nearFirst = firstBend with { Y = a.Y + .3 };
        editor.Handle(new(CanvasAction.Move), nearFirst);
        Assert.True(editor.Guide(a).Horizontal);
        Assert.Equal(firstBend, editor.Guide(a).End);
        editor.Handle(new(CanvasAction.Down), nearFirst);

        var nearSecond = secondBend with { X = x - .4 };
        editor.Handle(new(CanvasAction.Move), nearSecond);
        Assert.True(editor.Guide(a).Vertical);
        Assert.Equal(secondBend, editor.Guide(a).End);
        editor.Handle(new(CanvasAction.Down), nearSecond);

        editor.Handle(new(CanvasAction.Move), pointer);
        var guide = editor.Guide(a);
        Assert.True(guide.Snapped);
        Assert.True(guide.Allowed);
        Assert.Equal(b, guide.End);
        Assert.True(guide.Horizontal);
        editor.Handle(new(CanvasAction.Down), pointer);
        var wire = Assert.Single(project.Model.Circuit.Wires);
        Assert.Equal(destination, wire.End);
        Assert.Equal(new[] { firstBend, secondBend }, wire.ControlPoints);
    }

    [Fact]
    public void HoveringShortWireShowsBothBreadboardHolesInOneLabel()
    {
        using var environment = new Stage4TestEnvironment();
        var project = environment.Project;
        var board = environment.Mockup.Board!;
        var start = WireEndpoint.Hole(board.Id, "left/C/08");
        var end = WireEndpoint.Hole(board.Id, "left/D/08");
        var first = WireGeometry.Resolve(project.Model, start)!.Value;
        var last = WireGeometry.Resolve(project.Model, end)!.Value;
        var wire = new Wire(start, end);
        project.Model.Circuit.PutWire(wire);
        project.Refresh();

        project.Wiring.Handle(new(CanvasAction.Move), new((first.X + last.X) / 2, (first.Y + last.Y) / 2));
        Assert.Equal("Провод на макетной плате: C8 — D8", project.Wiring.EndpointSummary);
        project.Wiring.Handle(new(CanvasAction.Move), new(-10, -10));
        Assert.Null(project.Wiring.EndpointSummary);
    }

    [Fact]
    public void EndpointFollowsMovingComponentAndDuplicateIsDirectionIndependent()
    {
        using var e=new Stage4TestEnvironment(); var p=e.Project; var c=p.Add(p.Library.Single(d=>d.Id=="resistor"))!;
        var a=WireEndpoint.Contact(c.Model.Id,c.Footprint.Contacts[0].Id);
        var b=WireEndpoint.Hole(e.Mockup.Board!.Id,e.Mockup.Board.Definition.Holes[0].Id);
        var wire=new Wire(a,b); Assert.Null(WireGeometry.Validate(p.Model,wire)); p.Model.Circuit.PutWire(wire);
        Assert.Contains("существует",WireGeometry.Validate(p.Model,new Wire(b,a))!);
        var before=WireGeometry.Resolve(p.Model,a)!.Value;
        c.MockupPlacement.MoveTo(c.MockupPlacement.X+5.08,c.MockupPlacement.Y);
        Assert.Equal(before.X+5.08,WireGeometry.Resolve(p.Model,a)!.Value.X,8); Assert.Equal(a,wire.Start);
        Assert.NotNull(WireGeometry.Validate(p.Model,new Wire(WireEndpoint.Contact(Guid.NewGuid(),"absent"),b)));
    }
    [Fact]
    public void ZeroPhysicalLengthIsRejectedEvenWithDifferentEndpointKinds()
    {
        using var e=new Stage4TestEnvironment(); var p=e.Project; var c=p.Add(p.Library.Single(d=>d.Id=="resistor"))!;
        var board=e.Mockup.Board!; var hole=board.Definition.Holes[0];
        c.MockupPlacement.MoveTo(board.X+hole.Position.X,board.Y+hole.Position.Y);
        var wire=new Wire(WireEndpoint.Contact(c.Model.Id,c.Footprint.Contacts[0].Id),WireEndpoint.Hole(board.Id,hole.Id));
        Assert.Contains("Нулевая",WireGeometry.Validate(p.Model,wire)!);
    }
    [Fact]
    public void CreationPreviewEscAndInvalidEndDragHaveNoPartialHistory()
    {
        using var e=new Stage4TestEnvironment(); var p=e.Project; var editor=p.Wiring;
        var board=e.Mockup.Board!; var holes=board.Definition.Holes.Take(2).ToArray();
        LayoutPoint Point(int i)=>new(board.X+holes[i].Position.X,board.Y+holes[i].Position.Y);
        editor.IsWiring=true;
        editor.Handle(new(CanvasAction.Down),Point(0)); Assert.NotNull(editor.PreviewStart);
        editor.Handle(new(CanvasAction.Up),Point(0)); Assert.NotNull(editor.PreviewStart);
        editor.Handle(new(CanvasAction.Cancel),Point(0)); Assert.Null(editor.PreviewStart); Assert.False(p.CanUndo);
        editor.Handle(new(CanvasAction.Down),Point(0)); editor.Handle(new(CanvasAction.Down),Point(1));
        Assert.Single(p.Model.Circuit.Wires); Assert.Equal(1,p.History.Count);
        var snapshot=new ProjectSnapshot(p.Model);
        editor.Handle(new(CanvasAction.Down),Point(0)); editor.Handle(new(CanvasAction.Move),new(-100,-100)); editor.Handle(new(CanvasAction.Up),new(-100,-100));
        Assert.True(snapshot.Matches(p.Model)); Assert.Equal(1,p.History.Count);
    }
    [Fact]
    public void InsertionAndOccupiedHoleStateUndoTogether()
    {
        using var e=new Stage4TestEnvironment(); var p=e.Project; var c=p.Add(p.Library.Single(d=>d.Id=="resistor"))!;
        var board=e.Mockup.Board!; var hole=board.Definition.Holes.Single(h=>h.Id=="left/A/01");
        p.History.Clear(); p.BeginGesture("insert");
        Assert.True(e.Mockup.TryPlace(c,new(board.X+hole.Position.X,board.Y+hole.Position.Y,90)));
        p.EndGesture(); Assert.Equal(2,p.Model.Bindings.Count); var bound=new ProjectSnapshot(p.Model);
        p.UndoCommand.Execute(null); Assert.Empty(p.Model.Bindings);
        p.RedoCommand.Execute(null); Assert.True(bound.Matches(p.Model));
        var doc=e.Session.Capture();
        var restored=Core.Documents.ProjectDocumentResolver.Resolve(doc,p.Library,p.Model.Footprints,board.Definition,new Core.Services.ComponentInsertionService());
        Assert.True(bound.Matches(restored));
    }
    [Fact]
    public void ReattachingEndpointAndRecoloringAreIndependentUndoSteps()
    {
        using var e=new Stage4TestEnvironment(); var p=e.Project; var editor=p.Wiring; var b=e.Mockup.Board!;
        var holes=b.Definition.Holes.Take(3).ToArray();
        LayoutPoint Point(int i)=>new(b.X+holes[i].Position.X,b.Y+holes[i].Position.Y);
        editor.IsWiring=true; editor.Handle(new(CanvasAction.Down),Point(0)); editor.Handle(new(CanvasAction.Down),Point(1));
        p.History.Clear();
        editor.Handle(new(CanvasAction.Down),Point(1)); editor.Handle(new(CanvasAction.Move),Point(2)); editor.Handle(new(CanvasAction.Up),Point(2));
        Assert.Equal(holes[2].Id,p.Model.Circuit.Wires[0].End.TerminalId); Assert.Equal(1,p.History.Count);
        editor.Color=WirePalette.Colors[3]; Assert.Equal(2,p.History.Count);
        p.UndoCommand.Execute(null); Assert.Equal(WirePalette.Colors[0],p.Model.Circuit.Wires[0].Color);
        p.UndoCommand.Execute(null); Assert.Equal(holes[1].Id,p.Model.Circuit.Wires[0].End.TerminalId);
    }
    [Fact]
    public void MovingInsertedComponentKeepsContactEndpointWhileChangingHole()
    {
        using var e=new Stage4TestEnvironment(); var p=e.Project; var c=p.Add(p.Library.Single(d=>d.Id=="resistor"))!;
        var b=e.Mockup.Board!; var hole=b.Definition.Holes.Single(h=>h.Id=="left/A/01");
        Assert.True(e.Mockup.TryPlace(c,new(b.X+hole.Position.X,b.Y+hole.Position.Y,90)));
        var endpoint=WireEndpoint.Contact(c.Model.Id,c.Footprint.Contacts[0].Id);
        var wire=new Wire(endpoint,WireEndpoint.Hole(b.Id,b.Definition.Holes.Last().Id)); p.Model.Circuit.PutWire(wire); p.Refresh();
        var oldBinding=p.Model.Bindings.First(x=>x.ContactId==endpoint.TerminalId);
        var initial=WireGeometry.Resolve(p.Model,endpoint)!.Value;
        Assert.True(e.Mockup.TryPlace(c,new(c.MockupPlacement.X,c.MockupPlacement.Y+b.Definition.HolePitch,90)));
        Assert.NotEqual(oldBinding.HoleId,p.Model.Bindings.First(x=>x.ContactId==endpoint.TerminalId).HoleId);
        Assert.Equal(endpoint,p.Model.Circuit.Wires.Single().Start);
        Assert.Equal(initial.Y+b.Definition.HolePitch,WireGeometry.Resolve(p.Model,endpoint)!.Value.Y,8);
    }

}
