using CircuitEditor.App.ViewModels;
using CommunityToolkit.Mvvm.Input;
namespace CircuitEditor.App.Interaction;
public static class ShortcutCommands
{
    public static void Execute(MainViewModel vm,string id)
    {
        var canvas=vm.SelectedWorkspace.Kind is WorkspaceKind.Mockup or WorkspaceKind.Schematic;
        void Input(CanvasAction action)=> (vm.SelectedWorkspace.Kind==WorkspaceKind.Mockup ? vm.Mockup.InputCommand:vm.Schematic.InputCommand).Execute(new CanvasInput(action));
        var rotateHeldItem = id == "Rotate" && vm.IsMockup && vm.Mockup.CanRotateDuringDrag;
        if(vm.Project.InGesture && id is not ("Cancel" or "Select" or "Help") && !rotateHeldItem)
        {vm.StatusMessage="Завершите жест или нажмите Esc перед другой командой.";return;}
        IRelayCommand? command=id switch
        {
            "Help"=>vm.ShortcutHelpCommand,"New"=>vm.Session?.NewCommand,"Open"=>vm.Session?.OpenCommand,
            "Documentation"=>vm.DocumentationCommand,
            "Save"=>vm.Session?.SaveCommand,"SaveAs"=>vm.Session?.SaveAsCommand,
            "Undo"=>vm.UndoActiveCommand,"Redo"=>vm.RedoActiveCommand,"Cut"=>vm.CutActiveCommand,"Copy"=>vm.CopyActiveCommand,"Paste"=>vm.PasteActiveCommand,
            "Duplicate"=>vm.DuplicateActiveCommand,"SelectAll"=>vm.SelectAllActiveCommand,
            "Check"=>vm.Analysis?.CheckCommand,"Calculate"=>vm.Analysis?.CalculateCommand,"Calculator"=>vm.CalculatorCommand,
            "RunSketch"=>vm.Simulation?.RunOrStopCommand,
            "SimulationPanel"=>vm.Simulation?.ShowConfigurationCommand,
            "CodeFind"=>vm.Code.FindCommand,"CodeReplace"=>vm.Code.ReplaceCommand,"CodeLine"=>vm.Code.GoToCommand,
            "CheckSketch"=>vm.CheckSketchCommand,"ShowSerial"=>vm.ShowSerialCommand,
            "Theme"=>vm.ToggleThemeCommand,"Png"=>vm.Exports?.PngCommand,"Svg"=>vm.Exports?.SvgCommand,"Bom"=>vm.Exports?.BomCommand,_=>null
        };
        if(command is not null){if(command.CanExecute(null))command.Execute(null);return;}
        if (id.StartsWith("Code", StringComparison.Ordinal))
        {
            var action = id[4..];
            if (action is "FindNext" or "FindPrevious" && string.IsNullOrEmpty(vm.Code.SearchText))
                vm.Code.FindCommand.Execute(null);
            else
                vm.Code.EditorActionCommand.Execute(action);
            return;
        }
        if(id.StartsWith("Tab",StringComparison.Ordinal)&&int.TryParse(id.AsSpan(3),out var index)&&(uint)index<(uint)vm.Workspaces.Count)vm.SelectedWorkspace=vm.Workspaces[index];
        else if(id is "NextTab" or "PreviousTab")
        {var indexOf=vm.Workspaces.ToList().IndexOf(vm.SelectedWorkspace);vm.SelectedWorkspace=vm.Workspaces[(indexOf+(id=="NextTab"?1:vm.Workspaces.Count-1))%vm.Workspaces.Count];}
        else if(vm.SelectedWorkspace is ThreeDViewModel scene)
        {
            switch (id)
            {
                case "Cancel": case "Select": scene.CancelEditCommand.Execute(null); break;
                case "Rotate": scene.RotateEditCommand.Execute(null); break;
                case "Delete": scene.DeleteEditCommand.Execute(null); break;
                case "Wire": scene.ToggleWireCommand.Execute(null); break;
                case "Note": vm.Mockup.BeginNoteCommand.Execute(null); break;
                case "Measure": vm.Mockup.ToggleRulerCommand.Execute(null); break;
                case "InspectNet": vm.Mockup.IsNetInspectionActive = !vm.Mockup.IsNetInspectionActive; break;
                case "WireLabels": vm.Mockup.ToggleWireLabelsCommand.Execute(null); break;
                case "Grid": scene.ShowGrid = !scene.ShowGrid; break;
                case "FocusSelection": scene.FocusSelectionCommand.Execute(null); break;
                case "ZoomIn": scene.ZoomEditCommand.Execute("in"); break;
                case "ZoomOut": scene.ZoomEditCommand.Execute("out"); break;
                case "Fit": scene.FitCommand.Execute(null); break;
                case "Reset": scene.ResetCameraCommand.Execute(null); break;
                case "SceneTop": scene.TopCommand.Execute(null); break;
                case "SceneFront": scene.FrontCommand.Execute(null); break;
                case "SceneIso": scene.IsometricCommand.Execute(null); break;
                case "SceneObj": if (vm.Exports?.ObjCommand.CanExecute(null) == true) vm.Exports.ObjCommand.Execute(null); break;
            }
        }
        else if(canvas)
        {
            switch(id)
            {
                case "Cancel":case "Select":Input(CanvasAction.Cancel);break;
                case "Rotate":Input(CanvasAction.Rotate);break;
                case "Delete":Input(CanvasAction.Delete);break;
                case "Wire":
                    if(vm.IsMockup)vm.Mockup.SelectToolCommand.Execute(vm.Project.Wiring.IsWiring ? "Select" : "Wire");
                    else vm.Schematic.IsWiring = !vm.Schematic.IsWiring;
                    break;
                case "Note":if(vm.IsMockup)vm.Mockup.BeginNoteCommand.Execute(null);break;
                case "Measure":if(vm.IsMockup)vm.Mockup.ToggleRulerCommand.Execute(null);break;
                case "WireLabels":if(vm.IsMockup)vm.Mockup.ToggleWireLabelsCommand.Execute(null);break;
                case "Grid":if(vm.IsMockup)vm.Mockup.ShowGrid=!vm.Mockup.ShowGrid;break;
                case "InspectNet":if(vm.IsMockup)vm.Mockup.IsNetInspectionActive=!vm.Mockup.IsNetInspectionActive;break;
                case "FocusSelection":if(vm.IsMockup)vm.Mockup.FocusSelectionCommand.Execute(null);break;
                case "Fit":WorkspaceViewport.Fit(vm);break;
                case "Reset":(vm.SelectedWorkspace.Kind==WorkspaceKind.Mockup?vm.Mockup.ResetViewCommand:vm.Schematic.ResetViewCommand).Execute(null);break;
                case "ZoomIn":case "ZoomOut":
                    var mock=vm.SelectedWorkspace.Kind==WorkspaceKind.Mockup;
                    (mock?vm.Mockup.InputCommand:vm.Schematic.InputCommand).Execute(new CanvasInput(CanvasAction.Wheel,
                        (mock?vm.Mockup.ViewportWidth:vm.Schematic.ViewportWidth)/2,(mock?vm.Mockup.ViewportHeight:vm.Schematic.ViewportHeight)/2,Delta:id=="ZoomIn"?120:-120));break;
            }
        }
    }
}
