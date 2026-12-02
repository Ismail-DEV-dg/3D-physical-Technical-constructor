using CircuitEditor.Core.Chips;
using CircuitEditor.Core.Code;
using CircuitEditor.Core.Documents;
using CircuitEditor.Core.Electronics;
using CircuitEditor.Core.Inputs;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Netlist;
using CircuitEditor.Core.Services;
using CircuitEditor.Core.Simulation;
using CircuitEditor.Core.Validation;
using CircuitEditor.Infrastructure.Repositories;
using CircuitEditor.Simulation.Components;
using CircuitEditor.Simulation.Engine;
using CircuitEditor.Simulation.Scenarios;
using CircuitEditor.Simulation.Sketches;

namespace CircuitEditor.Tests;

public sealed class ProjectSampleTests
{
    public static IEnumerable<object[]> SketchExamples() =>
        new JsonProjectSampleRepository().Load().Where(sample => sample.ComponentId is null)
            .Select(sample => new object[] { sample.File });

    [Theory]
    [MemberData(nameof(SketchExamples))]
    public void EverySampleRunsItsSavedSketch(string file)
    {
        var samples = new JsonProjectSampleRepository();
        var sample = Assert.Single(samples.Load(), item => item.File == file);
        using var env = new Stage4TestEnvironment();
        var loaded = env.Repository.Load(samples.PathFor(sample));
        Assert.True(loaded.Success, loaded.Error);
        var document = loaded.Value!;
        Assert.Same(document.Sketch, document.Sketch.WithEntryPoints());
        var families = new JsonLogicFamilyRepository();
        var project = ProjectDocumentResolver.Resolve(document, env.Project.Library, env.Project.StandardFootprints,
            new JsonBreadboardRepository().Load().Value!, new ComponentInsertionService(), families.Load().Value);
        var library = new JsonElectricalLibraryRepository();
        if (file is "uno-lcd-clock.circ" or "uno-pc-clock.circ" or "uno-buzzer-tone.circ" or "uno-parking-sensor.circ" or "uno-pedestrian-crossing.circ" or "esp32-weather-station.circ")
            AssertNoErcErrors(project, library, new NetlistBuilder(library));
        var hostClock = new SampleHostClock();
        var factory = new SimulationSessionFactory(new NetlistBuilder(library), new DcSolver(library), new JsonSimulationModelRepository(),
            new ScenarioRunner(new JsonScenarioRepository()), [new LedBehavior(), new I2cLcdBehavior(), new OledBehavior(),
                new Dht22Behavior(), new ButtonBehavior(), new BuzzerBehavior(), new UltrasonicBehavior(), new ChipBehavior(families, new ChipEvaluator())],
            sketches: new SketchRunner(new JsonCodeTemplateRepository(), hostClock));
        var session = factory.CreateForSketch(project, document.Sketch);
        Assert.False(session.State.IsHalted, session.State.Failure);
        if (file == "uno-parking-sensor.circ")
        {
            CheckParkingSensor(session, project);
            return;
        }
        if (file == "uno-blink.circ")
        {
            var emptySketch = factory.CreateForSketch(project, document.Sketch with { Text = SketchDocument.StarterText });
            Assert.False(emptySketch.State.IsHalted, emptySketch.State.Failure);
        }
        var leds = project.Circuit.Components.Where(part => part.Definition.Id == "led").ToArray();
        var buttons = project.Circuit.Components.Where(part => part.Definition.Id == "button").ToArray();
        HashSet<string> patterns = [];
        List<string> trafficPhases = [];
        List<double> brightness = [];
        List<string> displayFrames = [];
        var buzzer = project.Circuit.Components.FirstOrDefault(part => part.Definition.Id == "buzzer");
        HashSet<string> buzzerStates = [];
        var display = project.Circuit.Components.FirstOrDefault(part => part.Definition.Id is "lcd1602-i2c" or "oled-ssd1306");
        var limit = file switch
        {
            "uno-lcd-clock.circ" or "esp32-weather-station.circ" => 2_500_000,
            "uno-pedestrian-crossing.circ" => 6_000_000,
            _ => 850_000
        };
        while (session.State.Microseconds < limit)
        {
            var time = session.State.Microseconds;
            if (file == "uno-pc-clock.circ" && time == 150_000)
                hostClock.UtcNow = hostClock.UtcNow.AddSeconds(1);
            if (file == "uno-button.circ" && time == 100_000) Press(session, buttons[0], true);
            if (file == "uno-button.circ" && time == 300_000) Press(session, buttons[0], false);
            if (file == "decoder.circ" && time == 100_000) Press(session, buttons[0], true);
            if (file == "shift-register.circ" && time == 10_000) Press(session, buttons[0], true);
            if (file == "shift-register.circ" && time == 110_000) Press(session, buttons[0], false);
            if (file == "uno-pedestrian-crossing.circ" && time == 100_000) Press(session, buttons[0], true);
            if (file == "esp32-weather-station.circ" && time == 500_000)
            {
                var sensor = project.Circuit.Components.Single(part => part.Definition.Id == "dht22");
                Assert.True(session.SetInput(sensor.Id, ComponentInput.Temperature, 31));
                Assert.True(session.SetInput(sensor.Id, ComponentInput.Humidity, 65));
            }
            var frame = session.Step();
            Assert.False(frame.IsHalted, frame.Failure);
            Assert.DoesNotContain(frame.Diagnostics, diagnostic => diagnostic.IsError);
            if (buzzer is not null) buzzerStates.Add(frame.Components[buzzer.Id].Text ?? "");
            var pattern = string.Concat(leds.Select(led => frame.Components[led.Id].Intensity > 0 ? '1' : '0'));
            patterns.Add(pattern);
            if (file == "uno-pedestrian-crossing.circ" && (trafficPhases.Count == 0 || trafficPhases[^1] != pattern))
                trafficPhases.Add(pattern);
            if (file == "uno-pwm.circ") brightness.Add(frame.Components[leds[0].Id].Intensity);
            if (display is not null && frame.Components[display.Id].Text is { } text
                && (displayFrames.Count == 0 || displayFrames[^1] != text))
                displayFrames.Add(text);
        }
        switch (file)
        {
            case "uno-blink.circ" or "uno-button.circ" or "uno-millis.circ":
                Assert.Contains("0", patterns);
                Assert.Contains("1", patterns);
                break;
            case "uno-pwm.circ":
                Assert.True(brightness.Min() > 0);
                Assert.True(brightness.Max() > brightness.Min());
                break;
            case "uno-two-leds.circ":
                Assert.Equal(new[] { "01", "10" }, patterns.Order());
                break;
            case "i2c-lcd.circ":
                Assert.Contains(session.State.Components.Values, part => part.Text == "Circuit Editor");
                break;
            case "esp32-dht22.circ":
                var sensor = project.Circuit.Components.Single(part => part.Definition.Id == "dht22");
                string Reading(ComponentInput key) => sensor.Inputs.Values[key].ToString("G", System.Globalization.CultureInfo.InvariantCulture);
                Assert.Equal(new[] { "DHT22: Temperature", Reading(ComponentInput.Temperature),
                    "DHT22: Humidity", Reading(ComponentInput.Humidity) }, session.State.Serial.Select(line => line.Text));
                break;
            case "decoder.circ":
                Assert.Contains("1000", patterns);
                Assert.Contains("0100", patterns);
                break;
            case "shift-register.circ":
                Assert.Contains("10000000", patterns);
                break;
            case "uno-lcd-clock.circ":
                Assert.Equal(new[] { "23:59:58", "23:59:59", "00:00:00" },
                    displayFrames.Where(text => text.Contains("HH:MM:SS"))
                        .SelectMany(text => text.Split(' ', '\r', '\n')).Where(text => text.Length == 8 && char.IsDigit(text[0])));
                break;
            case "uno-pc-clock.circ":
                Assert.Equal(new[] { "23:59:59        \n30.11.2026", "00:00:00        \n01.12.2026" }, displayFrames);
                break;
            case "uno-buzzer-tone.circ":
                Assert.Equal(new[] { "", "440 Гц", "660 Гц" }, buzzerStates.Order(StringComparer.Ordinal));
                break;
            case "uno-pedestrian-crossing.circ":
                Assert.Equal(new[] { "001", "010", "100", "110", "001" }, trafficPhases);
                break;
            case "esp32-weather-station.circ":
                Assert.Contains(displayFrames, text => text.Contains("Temp: 25") && text.Contains("Humidity: 50"));
                Assert.Contains(displayFrames, text => text.Contains("Temp: 31") && text.Contains("Humidity: 65"));
                Assert.Contains(session.State.Serial, line => line.Text == "31");
                Assert.Contains(session.State.Serial, line => line.Text == "65");
                break;
            default: throw new InvalidOperationException("У примера отсутствует проверка результата.");
        }
    }

    [Theory]
    [InlineData("uno-blink.circ")]
    [InlineData("i2c-lcd.circ")]
    [InlineData("esp32-dht22.circ")]
    [InlineData("decoder.circ")]
    [InlineData("shift-register.circ")]
    public void SampleOpensPassesErcAndShowsItsBehavior(string file)
    {
        var samples = new JsonProjectSampleRepository();
        var sample = Assert.Single(samples.Load(), item => item.File == file);
        Assert.NotEmpty(sample.Description);
        using var env = new Stage4TestEnvironment();
        var data = env.Repository.Load(samples.PathFor(sample));
        Assert.True(data.Success, data.Error);
        var document = data.Value!;
        Assert.Equal(4, document.SchemaVersion);
        Assert.NotEmpty(document.Sketch.Text);
        var families = new JsonLogicFamilyRepository();
        var project = ProjectDocumentResolver.Resolve(document, env.Project.Library, env.Project.StandardFootprints,
            new JsonBreadboardRepository().Load().Value!, new ComponentInsertionService(), families.Load().Value);
        var library = new JsonElectricalLibraryRepository();
        var nets = new NetlistBuilder(library);
        AssertNoErcErrors(project, library, nets);

        var factory = new SimulationSessionFactory(nets, new DcSolver(library), new JsonSimulationModelRepository(),
            new ScenarioRunner(new JsonScenarioRepository()), [new LedBehavior(), new I2cLcdBehavior(),
                new Dht22Behavior(), new ButtonBehavior(), new ChipBehavior(families, new ChipEvaluator())]);
        var session = factory.Create(project, Assert.IsType<ScenarioConfiguration>(project.SimulationSetup.Scenario));
        var leds = project.Circuit.Components.Where(part => part.Definition.Id == "led").ToArray();
        var buttons = project.Circuit.Components.Where(part => part.Definition.Id == "button").ToArray();
        List<string> patterns = [];
        while (session.State.Microseconds < 1_000_000)
        {
            var t = session.State.Microseconds;
            if (file == "shift-register.circ" && t == 0) Press(session, buttons[0], true);
            if (file == "shift-register.circ" && t == 110_000) Press(session, buttons[0], false);
            if (file == "decoder.circ" && t == 250_000) Press(session, buttons[0], true);
            if (file == "decoder.circ" && t == 500_000) { Press(session, buttons[0], false); Press(session, buttons[1], true); }
            if (file == "decoder.circ" && t == 750_000) Press(session, buttons[0], true);
            var state = session.Step();
            Assert.False(state.IsHalted, state.Failure);
            Assert.DoesNotContain(state.Diagnostics, diagnostic => diagnostic.IsError);
            if (leds.Length > 0)
                patterns.Add(string.Concat(leds.Select(led => state.Components[led.Id].Intensity > 0 ? '1' : '0')));
        }

        switch (file)
        {
            case "uno-blink.circ":
                Assert.Contains("0", patterns);
                Assert.Contains("1", patterns);
                break;
            case "i2c-lcd.circ":
                Assert.Contains(session.State.Components.Values, item => item.Active && item.Text == "Circuit Editor");
                break;
            case "esp32-dht22.circ":
                Assert.Contains(session.State.Serial, line => line.Text.Contains("DHT22") && line.Text.Contains("Temperature") && line.Text.Contains("Humidity"));
                break;
            case "decoder.circ":
                Assert.Equal(new[] { "1000", "0100", "0010", "0001" }, patterns.Where(pattern => pattern.Contains('1')).Distinct());
                break;
            case "shift-register.circ":
                Assert.Contains("10000000", patterns);
                Assert.Contains("11110000", patterns);
                Assert.True(patterns.Distinct().Count() >= 6);
                break;
        }
    }

    private static void CheckParkingSensor(SimulationSession session, CircuitProject project)
    {
        var sensor = project.Circuit.Components.Single(part => part.Definition.Id == "hc-sr04");
        var buzzer = project.Circuit.Components.Single(part => part.Definition.Id == "buzzer");
        var medium = Observe(55);
        var near = Observe(15);
        var far = Observe(120);
        Assert.Contains(1000, medium);
        Assert.DoesNotContain(2000, medium);
        Assert.Contains(2000, near);
        Assert.DoesNotContain(1000, near);
        Assert.All(far, frequency => Assert.Equal(0, frequency));
        Assert.True(near.Count(frequency => frequency > 0) > medium.Count(frequency => frequency > 0));
        foreach (var distance in new[] { "55", "15", "120" })
            Assert.Contains(session.State.Serial, line => line.Text == distance);

        List<double> Observe(int distance)
        {
            Assert.True(session.SetInput(sensor.Id, ComponentInput.Distance, distance));
            var start = session.State.Microseconds;
            var tones = new List<double>();
            while (session.State.Microseconds < start + 1_500_000)
            {
                var frame = session.Step();
                Assert.False(frame.IsHalted, frame.Failure);
                Assert.DoesNotContain(frame.Diagnostics, diagnostic => diagnostic.IsError);
                if (frame.Microseconds >= start + 650_000)
                    tones.Add(frame.Components[buzzer.Id].ToneFrequencyHz ?? 0);
            }
            return tones;
        }
    }

    internal static void AssertNoErcErrors(CircuitProject project, JsonElectricalLibraryRepository library, NetlistBuilder nets)
    {
        IErcRule[] rules = [new SupplyShortRule(), new SourceConflictRule(), new BatteryShortRule(),
            new EspOvervoltageRule(), new DisconnectedSupplyRule(), new ChipSupplyRule(), new RequiredPinRule(),
            new I2cAddressRule(), new LedResistorRule(), new LedShortRule(), new PinDirectionRule()];
        var errors = new ErcService(library, rules).Check(project, nets.Build(project))
            .Where(issue => issue.Severity == ErcSeverity.Error);
        Assert.Empty(errors);
    }

    private static void Press(SimulationSession session, Component button, bool pressed) =>
        Assert.True(session.SetInput(button.Id, ComponentInput.ButtonPressed, pressed ? 1 : 0));

    [Fact]
    public void OpeningExampleMarksCopyDirtyAndProtectsOriginal()
    {
        using var env = new Stage4TestEnvironment();
        var catalog = new JsonProjectSampleRepository();
        var session = new App.ViewModels.ProjectSessionViewModel(env.Project, env.Mockup, env.Schematic,
            env.Navigation, env.Repository, env, env, env, new JsonBreadboardRepository(), new ComponentInsertionService(),
            new JsonLogicFamilyRepository(), samples: catalog);
        var example = Assert.Single(session.Samples, item => item.Sample.File == "uno-blink.circ");
        example.OpenCommand.Execute(example.Sample);
        Assert.Empty(env.Errors);
        Assert.True(env.Project.IsDirty);
        Assert.StartsWith("* Новый проект", session.Title);
        env.Target = catalog.PathFor(example.Sample);
        session.SaveCommand.Execute(null);
        Assert.Contains("Пример защищён", Assert.Single(env.Errors));
        Assert.True(env.Project.IsDirty);
    }
}
