using CircuitEditor.Core.Code;
using CircuitEditor.Simulation.Engine;
using CircuitEditor.Simulation.Gpio;

namespace CircuitEditor.Simulation.Sketches;

internal sealed class SketchToneOutput(SimulationSession session, Guid controller)
{
    private const long MinimumFrequency = 31;
    private const long MaximumFrequency = ushort.MaxValue;
    private const long MicrosecondsPerSecond = 1_000_000;
    private const long MicrosecondsPerMillisecond = 1_000;
    private string? activePin;
    private GpioState? output;
    private long? expiresAt;
    private long? scheduledAt;

    public void Start(string pin, long frequency, long duration, CppToken source)
    {
        if (frequency is < MinimumFrequency or > MaximumFrequency || duration is < 0 or > uint.MaxValue)
        {
            session.RejectSketch(new($"tone(): частота от {MinimumFrequency} до {MaximumFrequency} Гц, длительность — от 0 до {uint.MaxValue} мс.",
                source.Line, source.Column, Code: "CODE_RUN"));
            return;
        }
        if (activePin is { } previous && previous != pin && Owns(previous)) return;
        var period = (MicrosecondsPerSecond + frequency / 2) / frequency;
        var next = new GpioState(GpioMode.Pwm, Duty: .5, PeriodMicroseconds: period, SoftwareTimed: true);
        if (!session.SetPin(new(controller, pin), next)) return;
        activePin = pin;
        output = next;
        expiresAt = duration == 0 ? null : session.ModelTime + duration * MicrosecondsPerMillisecond;
        ScheduleExpiration();
    }

    public void Stop(string pin)
    {
        if (pin != activePin) return;
        if (Owns(pin)) session.SetPin(new(controller, pin), new(GpioMode.Output, High: false));
        activePin = null;
        output = null;
        expiresAt = null;
    }

    private bool Owns(string pin) => ReferenceEquals(session.Circuit.Controllers[controller].Get(pin), output);

    private void ScheduleExpiration()
    {
        if (expiresAt is not { } due || scheduledAt is { } pending && pending <= due) return;
        scheduledAt = due;
        session.ScheduleSketchStep(due, () =>
        {
            if (scheduledAt != due) return;
            scheduledAt = null;
            if (expiresAt is { } expiration && expiration <= session.ModelTime && activePin is { } pin) Stop(pin);
            else ScheduleExpiration();
        });
    }
}
