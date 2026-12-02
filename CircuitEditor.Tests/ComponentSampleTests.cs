using System.Globalization;
using CircuitEditor.Core.Chips;
using CircuitEditor.Core.Documents;
using CircuitEditor.Core.Electronics;
using CircuitEditor.Core.Inputs;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Netlist;
using CircuitEditor.Core.Physical;
using CircuitEditor.Core.Services;
using CircuitEditor.Core.Simulation;
using CircuitEditor.Infrastructure.Repositories;
using CircuitEditor.Simulation.Components;
using CircuitEditor.Simulation.Engine;
using CircuitEditor.Simulation.Scenarios;
using CircuitEditor.Simulation.Sketches;

namespace CircuitEditor.Tests;

public sealed class ComponentSampleTests
{
    private static readonly string[] ManualLessons = ["splitter", "diode", "switch", "battery", "breadboard"];

    public static IEnumerable<object[]> Lessons() =>
        new JsonProjectSampleRepository().Load().Where(sample => sample.ComponentId is not null)
            .Select(sample => new object[] { sample.ComponentId! });

    [Fact]
    public void CatalogCoversTheStockLibraryAndIncludesABoundBreadboard()
    {
        using var env = new Stage4TestEnvironment();
        var samples = new JsonProjectSampleRepository();
        var entries = samples.Load();
        var documents = entries.Select(sample => Read(samples, sample, env)).ToArray();
        var covered = documents.SelectMany(document => document.Components).Select(part => part.DefinitionId).ToHashSet();
        Assert.All(env.Project.Library, part => Assert.Contains(part.Id, covered));
        Assert.Contains(documents, document => document.Bindings.Count > 0);
        Assert.Equal(entries.Count, entries.Select(sample => sample.File).Distinct().Count());
        Assert.Equal(entries.Count(sample => sample.ComponentId is not null),
            entries.Select(sample => sample.ComponentId).OfType<string>().Distinct().Count());
    }

    [Fact]
    public void SearchMatchesComponentNamesAndClearsWhenQueryIsRemoved()
    {
        using var env = new Stage4TestEnvironment(new JsonProjectSampleRepository());
        var session = env.Session;

        session.SampleSearch = "  АРДУИНО   резистор";
        Assert.Equal("uno-blink.circ", Assert.Single(session.Samples, item => item.MatchesSearch).Sample.File);
        session.SampleSearch = "фоторезистор освещенность";
        Assert.Equal("photoresistor", Assert.Single(session.Samples, item => item.MatchesSearch).Sample.ComponentId);
        session.SampleSearch = "несуществующий пример";
        Assert.False(session.HasSampleMatches);
        session.SampleSearch = "";
        Assert.All(session.Samples, item => Assert.True(item.MatchesSearch));
    }

    [Theory]
    [MemberData(nameof(Lessons))]
    public void ComponentLessonProducesItsAdvertisedResult(string componentId)
    {
        using var env = new Stage4TestEnvironment();
        var samples = new JsonProjectSampleRepository();
        var sample = Assert.Single(samples.Load(), item => item.ComponentId == componentId);
        var document = Read(samples, sample, env);
        Assert.Same(document.Sketch, document.Sketch.WithEntryPoints());
        var families = new JsonLogicFamilyRepository();
        var project = ProjectDocumentResolver.Resolve(document, env.Project.Library, env.Project.StandardFootprints,
            new JsonBreadboardRepository().Load().Value!, new ComponentInsertionService(), families.Load().Value);
        var library = new JsonElectricalLibraryRepository();
        var nets = new NetlistBuilder(library);
        ProjectSampleTests.AssertNoErcErrors(project, library, nets);
        IComponentBehavior[] behaviors = [new LedBehavior(), new RgbLedBehavior(), new RelayBehavior(), new ServoBehavior(),
            new SwitchBehavior(), new PotentiometerBehavior(), new Dht11Behavior(), new LcdBehavior(), new NpnBehavior(),
            new DiodeBehavior(), new SevenSegmentBehavior(), new PirBehavior(), new LdrBehavior(), new NtcBehavior()];
        var factory = new SimulationSessionFactory(nets, new DcSolver(library), new JsonSimulationModelRepository(),
            new ScenarioRunner(new JsonScenarioRepository()), behaviors, sketches: new SketchRunner(new JsonCodeTemplateRepository()));
        var session = ManualLessons.Contains(componentId) ? factory.Create(project, null) : factory.CreateForSketch(project, document.Sketch);
        var first = ReadFrames(session, 800);
        var part = project.Circuit.Components.FirstOrDefault(item => item.Definition.Id == componentId);
        var leds = project.Circuit.Components.Where(item => item.Definition.Id == "led").ToArray();
        ComponentSignal Signal(SimulationState state) => state.Components[part!.Id];
        string Pattern(SimulationState state) => string.Concat(leds.Select(led => state.Components[led.Id].Intensity > .001 ? '1' : '0'));

        switch (componentId)
        {
            case "capacitor" or "inductor":
                Assert.Contains(session.State.Diagnostics, issue => issue.Code == "SIM_UNSUPPORTED");
                Assert.Equal(3, project.Circuit.Wires.Count);
                break;
            case "arduino-nano":
                Assert.Contains(first, frame => Signal(frame).Intensity > 0);
                Assert.Contains(first, frame => Signal(frame).Intensity == 0);
                break;
            case "lcd1602":
                Assert.Equal(new[] { "Parallel LCD", "4-bit mode" }, Signal(session.State).Text!.Split('\n').Select(line => line.TrimEnd()));
                break;
            case "seven-segment":
                Assert.Contains(first, frame => Signal(frame).Segments == 0b00000110);
                Assert.Contains(first, frame => Signal(frame).Segments == 0b00000111);
                break;
            case "servo":
                var servoFrames = first.Concat(ReadFrames(session, 1500)).Select(frame => Signal(frame).Angle).ToArray();
                foreach (var target in new[] { 15, 90, 165 })
                    Assert.Contains(servoFrames, angle => Math.Abs(angle - target) < 1);
                break;
            case "rgb-led":
                var channels = first.Concat(ReadFrames(session, 600)).Select(frame => Signal(frame).Channels).ToArray();
                for (var i = 0; i < 3; i++)
                    Assert.Contains(channels, values => values[i] > 0 && values.Count(value => value > 0) == 1);
                break;
            case "relay":
                Assert.Contains(first, frame => Signal(frame).Active && Pattern(frame) == "01");
                Assert.Contains(first, frame => !Signal(frame).Active && Pattern(frame) == "10");
                break;
            case "npn":
                Assert.Contains(first, frame => Pattern(frame) == "0");
                Assert.Contains(first, frame => Pattern(frame) == "1");
                break;
            case "diode" or "splitter" or "battery" or "breadboard":
                Assert.Equal(componentId switch { "diode" => "10", "splitter" => "11", _ => "1" }, Pattern(session.State));
                if (componentId == "breadboard") Assert.Equal(4, project.Bindings.Count);
                break;
            case "switch":
                Assert.Equal("10", Pattern(session.State));
                Assert.True(session.SetInput(part!.Id, ComponentInput.SwitchPosition, 1));
                Assert.Equal("01", Pattern(session.Step()));
                break;
            case "pir":
                Assert.Equal("0", Pattern(session.State));
                Assert.True(session.SetInput(part!.Id, ComponentInput.Motion, 1));
                Assert.Equal("1", Pattern(ReadFrames(session, 120)[^1]));
                break;
            case "dht11":
                Assert.True(session.SetInput(part!.Id, ComponentInput.Temperature, 30));
                Assert.True(session.SetInput(part.Id, ComponentInput.Humidity, 62));
                ReadFrames(session, 400);
                Assert.Equal(new[] { "30", "62" }, session.State.Serial.TakeLast(2).Select(line => line.Text));
                break;
            case "potentiometer" or "photoresistor" or "thermistor":
                var before = LastAdc(session.State);
                if (componentId == "potentiometer") Assert.True(session.SetPotentiometer(part!.Id, PotentiometerPosition.MinimumAngle));
                else if (componentId == "photoresistor") Assert.True(session.SetInput(part!.Id, ComponentInput.Illuminance, 90));
                else Assert.True(session.SetInput(part!.Id, ComponentInput.Temperature, 60));
                var after = LastAdc(ReadFrames(session, 250)[^1]);
                if (componentId == "potentiometer") Assert.NotEqual(before, after);
                else Assert.True(after > before, $"{before} → {after}");
                break;
            default:
                throw new InvalidOperationException($"Урок {componentId} не проверен.");
        }
    }

    private static int LastAdc(SimulationState state) => int.Parse(state.Serial.Last().Text, CultureInfo.InvariantCulture);

    private static SimulationState[] ReadFrames(SimulationSession session, int count) => Enumerable.Range(0, count).Select(_ =>
    {
        var frame = session.Step();
        Assert.False(frame.IsHalted, frame.Failure);
        Assert.DoesNotContain(frame.Diagnostics, issue => issue.IsError);
        return frame;
    }).ToArray();

    private static ProjectDocument Read(JsonProjectSampleRepository samples, ProjectSample sample, Stage4TestEnvironment env)
    {
        var loaded = env.Repository.Load(samples.PathFor(sample));
        Assert.True(loaded.Success, $"{sample.File}: {loaded.Error}");
        return loaded.Value!;
    }
}
