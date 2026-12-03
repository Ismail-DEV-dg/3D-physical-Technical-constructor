using CircuitEditor.App.Interaction;
using CircuitEditor.App.Services;
using CircuitEditor.App.ViewModels;
using CircuitEditor.Core.Electronics;
using CircuitEditor.Core.Netlist;
using CircuitEditor.Infrastructure.Repositories;
using CircuitEditor.Simulation.Engine;
using CircuitEditor.Simulation.Scenarios;
using CircuitEditor.Simulation.Sketches;

namespace CircuitEditor.Tests;

public sealed class SketchLaunchTests
{
    [Fact]
    public void HeaderStartsAndStopsABatteryCircuitWithAnEmptySketch()
    {
        using var design = new ElectricalTestCircuit();
        var battery = design.Add("battery");
        var resistor = design.Add("resistor");
        var led = design.Add("led");
        design.Wire(battery, "+", resistor, "1");
        design.Wire(resistor, "2", led, "A");
        design.Wire(led, "K", battery, "-");
        design.Project.Refresh();
        design.Project.UpdateSketch(new(""));
        var scenarios = new JsonScenarioRepository();
        using var playback = CreatePlayback(scenarios);
        var pulse = new TestSimulationPulse();
        using var simulation = new SimulationViewModel(design.Project, playback, pulse, scenarios);

        Assert.Empty(simulation.State.Components);
        Assert.False(design.Project.IsComponentLocked(battery));
        simulation.RunOrStopCommand.Execute(null);
        Assert.True(SpinWait.SpinUntil(() =>
        {
            pulse.TickOnce();
            return simulation.State.Components.GetValueOrDefault(led.Model.Id)?.Intensity > 0;
        }, TimeSpan.FromSeconds(5)), simulation.State.Failure);
        Assert.Equal(Core.Code.SketchDocument.StarterText, design.Project.Model.Sketch.Text);
        Assert.True(simulation.CanStopFromHeader);
        simulation.RunOrStopCommand.Execute(null);
        Assert.Empty(simulation.State.Components);
        Assert.False(design.Project.IsComponentLocked(battery));
    }

    [Fact]
    public void HeaderButtonStopsTheSessionAndStartsAnewOnTheNextClick()
    {
        using var design = new ElectricalTestCircuit();
        design.Add("arduino-uno");
        design.Project.UpdateSketch(new(SketchExecutionTests.Blink));
        var scenarios = new JsonScenarioRepository();
        using var playback = CreatePlayback(scenarios);
        using var sim = new SimulationViewModel(design.Project, playback, new TestSimulationPulse(), scenarios);
        var starts = 0;
        sim.SketchStarted += (_, _) => starts++;

        Assert.False(sim.CanStopFromHeader);
        sim.RunOrStopCommand.Execute(null);
        Assert.True(sim.IsSketchRunning);
        Assert.True(sim.CanStopFromHeader);
        sim.RunOrStopCommand.Execute(null);
        Assert.False(sim.HasSession);
        Assert.False(sim.CanStopFromHeader);
        sim.RunOrStopCommand.Execute(null);
        Assert.True(sim.IsSketchRunning);
        Assert.Equal(2, starts);
    }

    [Fact]
    public void GlobalShortcutKeepsWorkspaceAndCircuitStartUsesSeparateSession()
    {
        using var design = new ElectricalTestCircuit();
        var uno = design.Add("arduino-uno");
        var env = design.Environment;
        var scenarios = new JsonScenarioRepository();
        using var playback = CreatePlayback(scenarios);
        var pulse = new TestSimulationPulse();
        using var sim = new SimulationViewModel(env.Project, playback, pulse, scenarios);
        using var main = new MainViewModel(env.Navigation, new ThemeService(new TestThemeResources()),
            new TestWindowService(), simulation: sim);

        env.Project.UpdateSketch(new("void setup() { pinMode(13, OUTPUT); digitalWrite(13, HIGH); } void loop() {}"));
        var threeD = main.Workspaces.Single(workspace => workspace.Kind == WorkspaceKind.ThreeD);
        main.SelectedWorkspace = threeD;
        ShortcutCommands.Execute(main, "RunSketch");
        Assert.Same(threeD, main.SelectedWorkspace);
        Assert.True(sim.IsSketchSession);
        Assert.True(Wait(() => sim.State.Components.GetValueOrDefault(uno.Model.Id)?.Intensity == 1));
        Assert.StartsWith("Код", sim.Status);

        Assert.False(sim.StartCircuitCommand.CanExecute(null));
        sim.StartCircuitCommand.Execute(null);
        Assert.True(sim.IsSketchSession);
        ShortcutCommands.Execute(main, "RunSketch");
        Assert.False(sim.HasSession);
        sim.StartCircuitCommand.Execute(null);
        Assert.False(sim.IsSketchSession);
        Assert.False(sim.CanStopFromHeader);
        Assert.False(sim.RunOrStopCommand.CanExecute(null));
        Assert.True(Wait(() => sim.State.Components.GetValueOrDefault(uno.Model.Id)?.Intensity == 0));
        Assert.StartsWith("Схема", sim.Status);
        sim.RunOrStopCommand.Execute(null);
        Assert.True(sim.IsCircuitSession);
        sim.StopCircuitCommand.Execute(null);
        Assert.False(sim.HasSession);

        env.Project.UpdateSketch(new("void setup() {}\nvoid loop() { unknown(); }"));
        ShortcutCommands.Execute(main, "RunSketch");
        Assert.True(Wait(() => sim.State.IsHalted));
        Assert.Same(main.Code, main.SelectedWorkspace);
        Assert.Equal(2, main.Code.RequestedLine);
        Assert.Contains(main.Diagnostics.Items, item => item.Code == "CODE_RUN");
        Assert.False(sim.IsRunning);

        bool Wait(Func<bool> condition) => SpinWait.SpinUntil(() =>
        {
            pulse.TickOnce();
            return condition();
        }, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task DraftComponentAppearsOnlyInTheNextSketchRun()
    {
        using var design = new ElectricalTestCircuit();
        var uno = design.Add("arduino-uno");
        design.Project.UpdateSketch(new(SketchExecutionTests.Blink));
        var scenarios = new JsonScenarioRepository();
        using var playback = CreatePlayback(scenarios);
        using var sim = new SimulationViewModel(design.Project, playback, new TestSimulationPulse(), scenarios);
        var starts = 0;
        sim.SketchStarted += (_, _) => starts++;

        Assert.Equal("Запустить код", sim.SketchPlaybackAction);
        sim.RunOrStopCommand.Execute(null);
        Assert.True(sim.IsSketchRunning);
        Assert.Equal("Остановить код", sim.SketchPlaybackAction);
        var started = await ReadSession();
        Assert.True(design.Project.IsComponentLocked(uno));
        Assert.False(sim.StopCircuitCommand.CanExecute(null));
        sim.StopCircuitCommand.Execute(null);

        var buzzer = design.Add("buzzer");
        Assert.False(design.Project.IsComponentLocked(buzzer));
        Assert.True(sim.IsSketchRunning);
        var draft = await ReadSession();
        Assert.Same(started, draft);
        Assert.DoesNotContain(draft.Circuit.Project.Circuit.Components, part => part.Id == buzzer.Model.Id);
        Assert.Equal(1, starts);

        sim.RunOrStopCommand.Execute(null);
        Assert.False(sim.HasSession);
        Assert.Equal("Запустить код", sim.SketchPlaybackAction);
        sim.RunOrStopCommand.Execute(null);
        var restarted = await ReadSession();
        Assert.NotSame(started, restarted);
        Assert.Contains(restarted.Circuit.Project.Circuit.Components, part => part.Id == buzzer.Model.Id);
        Assert.True(design.Project.IsComponentLocked(buzzer));

        async Task<SimulationSession> ReadSession()
        {
            TaskCompletionSource<SimulationSession> result = new(TaskCreationOptions.RunContinuationsAsynchronously);
            playback.Send(session => result.TrySetResult(session));
            return await result.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    private static SimulationPlayback CreatePlayback(JsonScenarioRepository scenarios)
    {
        var electrical = new JsonElectricalLibraryRepository();
        return new(new SimulationSessionFactory(new NetlistBuilder(electrical), new DcSolver(electrical),
            new JsonSimulationModelRepository(), new ScenarioRunner(scenarios), [new Simulation.Components.LedBehavior()],
            sketches: new SketchRunner(new JsonCodeTemplateRepository())));
    }
}
