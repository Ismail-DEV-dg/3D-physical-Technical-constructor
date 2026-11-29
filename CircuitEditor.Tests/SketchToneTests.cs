using CircuitEditor.Core.Code;
using CircuitEditor.Core.Simulation;
using CircuitEditor.Simulation.Gpio;

namespace CircuitEditor.Tests;

public sealed class SketchToneTests
{
    [Theory]
    [InlineData(BoardKind.Uno, "arduino-uno", "D8", 8)]
    [InlineData(BoardKind.Nano, "arduino-nano", "D8", 8)]
    [InlineData(BoardKind.Esp32, "esp32-devkit", "GPIO23", 23)]
    public void TimedToneShowsFrequencyAndRunsFollowingInstructions(BoardKind kind, string board, string pin, int number)
    {
        using var design = new ElectricalTestCircuit();
        var controller = design.Add(board);
        var buzzer = design.Add("buzzer");
        var ground = controller.Model.Definition.Pins.First(item => item.Type == Core.Models.PinType.Ground).Id;
        design.Wire(controller, pin, buzzer, "+");
        design.Wire(buzzer, "-", controller, ground);

        var session = SimulationScenarioTests.Create(design, sketch: new($$"""
            const int BUZZER = {{number}};
            void setup() {
              int frequency = 250 * 2;
              tone(BUZZER, frequency, 3);
              Serial.println(42);
              delay(10);
            }
            void loop() {}
            """, kind));

        Assert.False(session.State.IsHalted, session.State.Failure);
        Assert.Equal(0, Assert.Single(session.State.Serial).Microseconds);
        Assert.Equal("500 Гц", session.State.Components[buzzer.Model.Id].Text);
        Assert.True(session.State.Components[buzzer.Model.Id].Active);
        var gpio = session.Circuit.Controllers[controller.Model.Id];
        Assert.Equal(2_000, gpio.Period(pin));
        Assert.Equal(.5, gpio.Get(pin).Duty);
        Assert.Equal(DigitalLevel.High, gpio.OutputAt(pin, 0));
        Assert.Equal(DigitalLevel.Low, gpio.OutputAt(pin, 1_000));
        Assert.True(session.Step().Components[buzzer.Model.Id].Active);
        Assert.False(session.Step().Components[buzzer.Model.Id].Active);
        Assert.Equal(GpioMode.Output, gpio.Get(pin).Mode);
        Assert.False(gpio.Get(pin).High);
        Assert.True(session.SetPin(new(controller.Model.Id, pin), new(GpioMode.Output, High: true)));
        var steady = session.Observe().Components[buzzer.Model.Id];
        Assert.True(steady.Active);
        Assert.Null(steady.Text);
    }

    [Fact]
    public void RestartReplacesDeadlineAndNoToneStopsOnlyItsOwnPin()
    {
        using var design = new ElectricalTestCircuit();
        var uno = design.Add("arduino-uno");
        var session = SimulationScenarioTests.Create(design, sketch: new("""
            void setup() {
              tone(8, 500, 3);
              delay(2);
              tone(8, 1000, 4);
              noTone(7);
              tone(7, 250);
              delay(5);
              tone(7, 250, 0);
              delay(2);
              noTone(7);
            }
            void loop() {}
            """));
        var gpio = session.Circuit.Controllers[uno.Model.Id];
        Assert.Equal(2_000, gpio.Period("D8"));
        session.Advance();
        Assert.Equal(1_000, gpio.Period("D8"));
        Assert.Equal(GpioMode.Input, gpio.Get("D7").Mode);
        session.Advance();
        Assert.Equal(GpioMode.Pwm, gpio.Get("D8").Mode);
        for (var time = 3; time < 6; time++) session.Advance();
        Assert.Equal(GpioMode.Output, gpio.Get("D8").Mode);
        session.Advance();
        Assert.Equal(4_000, gpio.Period("D7"));
        session.Advance();
        Assert.Equal(GpioMode.Pwm, gpio.Get("D7").Mode);
        session.Advance();
        Assert.Equal(GpioMode.Output, gpio.Get("D7").Mode);
        Assert.False(gpio.Get("D7").High);
        Assert.False(session.HasHalted);
    }

    [Theory]
    [InlineData("tone(8, 0);")]
    [InlineData("tone(8, 440, -1);")]
    public void InvalidToneReportsLocation(string call)
    {
        using var design = new ElectricalTestCircuit();
        design.Add("arduino-uno");
        var session = SimulationScenarioTests.Create(design, sketch: new($"void setup() {{\n  {call}\n}}\nvoid loop() {{}}"));
        Assert.True(session.State.IsHalted);
        var error = Assert.Single(session.State.Diagnostics, diagnostic => diagnostic.IsError);
        Assert.Equal("CODE_RUN", error.Code);
        Assert.Equal(2, error.SketchLine);
        Assert.Equal(3, error.SketchColumn);
    }
}
