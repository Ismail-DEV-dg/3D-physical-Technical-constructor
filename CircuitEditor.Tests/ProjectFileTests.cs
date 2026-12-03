using System.IO;
using System.Text.Json;
using CircuitEditor.App.Interaction;
using CircuitEditor.Core.Breadboards;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Documents;
using CircuitEditor.Core.History;
using CircuitEditor.Core.Layout;
using CircuitEditor.Core.Wiring;
using CircuitEditor.Core.Models;
using CircuitEditor.Infrastructure.Repositories;
namespace CircuitEditor.Tests;
public sealed class ProjectFileTests
{
    [Fact]
    public void CanvasNoteFollowsThePointerAndMovesAsOneUndoableEdit()
    {
        using var environment = new Stage4TestEnvironment();
        var scene = environment.Mockup;
        var scale = PhysicalSettings.ToPixels(1);
        var x = scene.OffsetX + 10 * scale;
        var y = scene.OffsetY + 15 * scale;
        var inputs = scene.InputCommand;
        scene.BeginNoteCommand.Execute(null);
        inputs.Execute(new(CanvasAction.Down, x, y));
        inputs.Execute(new(CanvasAction.Up, x, y));
        scene.NoteText = "Контроллер";
        scene.NoteColorPicker.Hue = 120;
        scene.NoteColorPicker.Saturation = 1;
        scene.NoteColorPicker.Brightness = 1;
        scene.SaveNoteCommand.Execute(null);
        var note = Assert.Single(environment.Project.Model.MockupNotes);
        inputs.Execute(new(CanvasAction.Down, x, y));
        inputs.Execute(new(CanvasAction.Move, x + 2, y));
        Assert.Same(note, scene.DisplayNote(note));
        inputs.Execute(new(CanvasAction.Move, x + 5 * scale, y + 6 * scale));
        Assert.Equal(15, scene.DisplayNote(note).X, 6);
        Assert.Same(note, Assert.Single(environment.Project.Model.MockupNotes));
        inputs.Execute(new(CanvasAction.Up, x + 5 * scale, y + 6 * scale));
        var moved = Assert.Single(environment.Project.Model.MockupNotes);
        Assert.Equal(21, moved.Y, 6);
        Assert.Equal("#00FF00", moved.Color);
        Assert.Equal(note.FontSize, moved.FontSize);
        Assert.Equal(note.WidthScale, moved.WidthScale);
        Assert.False(scene.IsEditingNote);
        environment.Project.UndoCommand.Execute(null);
        Assert.Equal(note, Assert.Single(environment.Project.Model.MockupNotes));
    }

    [Fact]
    public void RoundTripUsesLibraryReferencesAndPreservesAllInstanceData()
    {
        using var e=new Stage4TestEnvironment();
        foreach(var d in e.Project.Library) e.Project.Add(d);
        var resistor=e.Project.Components.Single(c=>c.Model.Definition.Id=="resistor");
        var led=e.Project.Components.Single(c=>c.Model.Definition.Id=="led");
        var wire=new Wire(WireEndpoint.Contact(resistor.Model.Id,resistor.Footprint.Contacts[0].Id),
            WireEndpoint.Hole(e.Mockup.Board!.Id,e.Mockup.Board.Definition.Holes[0].Id),"#367a91",[new LayoutPoint(20,30)], isStraight: true);
        e.Project.Model.Circuit.PutWire(wire);
        e.Project.Model.SetMockupNotes([new MockupNote(12, 15, "Плата Arduino", 6, 1.75, "#7BD4F5")]);
        var document=e.Session.Capture(); var file=Path.Combine(e.Folder,"test.circ");
        Assert.Null(e.Repository.Save(file,document));
        var json=File.ReadAllText(file); Assert.DoesNotContain("defaultColor",json); Assert.DoesNotContain("holePitch",json);
        Assert.DoesNotContain("electricalPinId",json);
        using var parsed=JsonDocument.Parse(json);
        Assert.Equal(ProjectDocument.CurrentSchemaVersion,parsed.RootElement.GetProperty("schemaVersion").GetInt32());
        var res=parsed.RootElement.GetProperty("components").EnumerateArray().Single(c=>c.GetProperty("definitionId").GetString()=="resistor");
        Assert.False(res.TryGetProperty("color",out _));
        var read=e.Repository.Load(file); Assert.True(read.Success,read.Error);
        var restored=ProjectDocumentResolver.Resolve(read.Value!,e.Project.Library,e.Project.Model.Footprints,e.Mockup.Board.Definition,new Core.Services.ComponentInsertionService());
        Assert.True(new ProjectSnapshot(e.Project.Model).Matches(restored));
        Assert.Equal(document.View,read.Value!.View);
        Assert.True(Assert.Single(read.Value.Wires).IsStraight);
        Assert.Equal("#367A91", Assert.Single(restored.Circuit.Wires).Color);
        Assert.Equal("Плата Arduino", Assert.Single(restored.MockupNotes).Text);
        Assert.NotNull(led.Model.Color);
    }

    [Fact]
    public void LegacyCanvasNoteKeepsItsOriginalSizeAndColor()
    {
        var note = JsonSerializer.Deserialize<MockupNote>(
            """{"x":12,"y":15,"text":"Плата Arduino"}""", JsonProjectRepository.Options);
        Assert.Equal(new MockupNote(12, 15, "Плата Arduino"), note);
    }

    [Fact]
    public void CanvasNoteCanBeEditedRemovedAndRestored()
    {
        using var environment = new Stage4TestEnvironment();
        var scene = environment.Mockup;
        scene.BeginNoteCommand.Execute(null);
        scene.InputCommand.Execute(new(CircuitEditor.App.Interaction.CanvasAction.Down, 300, 120));
        scene.InputCommand.Execute(new(CanvasAction.Up, 300, 120));
        Assert.True(scene.IsEditingNote);
        scene.NoteText = "Плата Arduino";
        scene.SaveNoteCommand.Execute(null);
        Assert.False(scene.IsEditingNote);
        Assert.Equal("Плата Arduino", Assert.Single(environment.Project.Model.MockupNotes).Text);

        scene.InputCommand.Execute(new(CanvasAction.Up, 300, 120, RightClick: true));
        Assert.True(scene.CanDeleteNote);
        scene.NoteText = "Контроллер Arduino";
        scene.SaveNoteCommand.Execute(null);
        Assert.Equal("Контроллер Arduino", Assert.Single(environment.Project.Model.MockupNotes).Text);
        scene.InputCommand.Execute(new(CanvasAction.Up, 300, 120, RightClick: true));
        scene.DeleteNoteCommand.Execute(null);
        Assert.Empty(environment.Project.Model.MockupNotes);
        environment.Project.UndoCommand.Execute(null);
        Assert.Single(environment.Project.Model.MockupNotes);
        environment.Project.RedoCommand.Execute(null);
        Assert.Empty(environment.Project.Model.MockupNotes);
    }

    [Fact]
    public void BreadboardCanBeRemovedSavedWithoutBoardAndReinsertedFromPalette()
    {
        using var environment = new Stage4TestEnvironment();
        var scene = environment.Mockup;
        var project = environment.Project;
        var board = scene.Board!;
        var led = project.Add(project.Library.Single(definition => definition.Id == "led"))!;
        var hole = board.Definition.Holes.Single(item => item.Id == "left/A/08");
        var pose = BreadboardGeometry.World(board, hole.Position);
        Assert.True(scene.TryPlace(led, new(pose.X, pose.Y)));
        var placement = led.MockupPlacement.Copy();
        var wire = new Wire(WireEndpoint.Contact(led.Model.Id, led.Footprint.Contacts[0].Id),
            WireEndpoint.Hole(board.Id, "right/J/20"), "#ABCDEF");
        project.Model.Circuit.PutWire(wire);
        project.Refresh();

        var corner = BreadboardGeometry.World(board, new LayoutPoint(.5, .5));
        double X(double mm) => scene.OffsetX + PhysicalSettings.ToPixels(mm) * scene.Zoom;
        double Y(double mm) => scene.OffsetY + PhysicalSettings.ToPixels(mm) * scene.Zoom;
        scene.InputCommand.Execute(new(CanvasAction.Down, X(corner.X), Y(corner.Y)));
        scene.InputCommand.Execute(new(CanvasAction.Up, X(corner.X), Y(corner.Y)));
        scene.InputCommand.Execute(new(CanvasAction.Delete));
        Assert.Null(scene.Board);
        Assert.Empty(project.Model.Bindings);
        Assert.Empty(project.Model.Circuit.Wires);
        Assert.Equal(placement.X, Assert.Single(project.Components).MockupPlacement.X);

        project.UndoCommand.Execute(null);
        Assert.Equal(board.Id, scene.Board?.Id);
        Assert.NotEmpty(project.Model.Bindings);
        Assert.Equal(wire.Id, Assert.Single(project.Model.Circuit.Wires).Id);
        project.RedoCommand.Execute(null);
        var file = Path.Combine(environment.Folder, "without-board.circ");
        Assert.Null(environment.Repository.Save(file, environment.Session.Capture()));
        Assert.True(environment.Session.Load(file));
        Assert.Null(scene.Board);

        scene.InputCommand.Execute(new(CanvasAction.Drop, 410, 290, DefinitionId: "breadboard", PlacementRotation: 90));
        Assert.Equal(90, Assert.Single(project.Model.Breadboards).Rotation);
        scene.InputCommand.Execute(new(CanvasAction.Drop, 210, 190, DefinitionId: "breadboard"));
        Assert.Single(project.Model.Breadboards);
    }

    [Theory]
    [InlineData("{broken")]
    [InlineData("{\"schemaVersion\":99}")]
    [InlineData("{}")]
    public void DamagedAndFutureFilesNeverReplaceCurrentProject(string content)
    {
        using var e=new Stage4TestEnvironment(); e.Project.Add(e.Project.Library[0]);
        var before=new ProjectSnapshot(e.Project.Model); var file=Path.Combine(e.Folder,"bad.circ"); File.WriteAllText(file,content);
        Assert.False(e.Session.Load(file)); Assert.True(before.Matches(e.Project.Model)); Assert.Contains("открыть",e.Project.StatusMessage);
    }
    [Fact]
    public void MissingLibraryIdIsReportedBeforeSwappingProject()
    {
        using var e=new Stage4TestEnvironment(); e.Project.Add(e.Project.Library[0]);
        var before=new ProjectSnapshot(e.Project.Model); var document=e.Session.Capture();
        var bad=document with { Components=[document.Components[0] with {DefinitionId="missing-id"}] };
        var file=Path.Combine(e.Folder,"missing.circ"); Assert.Null(e.Repository.Save(file,bad));
        Assert.False(e.Session.Load(file)); Assert.Contains("missing-id",e.Project.StatusMessage); Assert.True(before.Matches(e.Project.Model));
    }
    [Fact]
    public void MigrationFrameworkUsesOnlyAnArtificialOldVersion()
    {
        using var e=new Stage4TestEnvironment(); var file=Path.Combine(e.Folder,"old.circ");
        Assert.Null(e.Repository.Save(file,e.Session.Capture() with {SchemaVersion=0,LibraryVersion="artificial"}));
        Assert.False(e.Repository.Load(file).Success);
        var migrated=new JsonProjectRepository([new TestOldProjectMigration(),new CircuitEditor.Infrastructure.Documents.ProjectMigrationV1ToV2(),new CircuitEditor.Infrastructure.Documents.ProjectMigrationV2ToV3(),new CircuitEditor.Infrastructure.Documents.ProjectMigrationV3ToV4()]).Load(file);
        Assert.True(migrated.Success,migrated.Error); Assert.Equal(ProjectDocument.CurrentSchemaVersion,migrated.Value!.SchemaVersion); Assert.Equal("1",migrated.Value.LibraryVersion);
    }
    [Fact]
    public void SaveCheckpointAndUnsavedGuardRespectCancelAndFailedSave()
    {
        using var e=new Stage4TestEnvironment(); e.Project.Add(e.Project.Library[0]);
        Assert.True(e.Project.IsDirty); Assert.False(e.Session.RequestClose());
        e.Target=Path.Combine(e.Folder,"saved.circ"); e.Session.SaveCommand.Execute(null);
        Assert.False(e.Project.IsDirty); Assert.DoesNotContain("*",e.Session.Title);
        e.Project.UndoCommand.Execute(null); Assert.True(e.Project.IsDirty);
        e.Project.RedoCommand.Execute(null); Assert.False(e.Project.IsDirty);
    }
}
