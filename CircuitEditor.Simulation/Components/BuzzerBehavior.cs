using CircuitEditor.Core.Electronics;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Simulation;

namespace CircuitEditor.Simulation.Components;

public sealed class BuzzerBehavior : IComponentBehavior
{
    public string ComponentType => "buzzer";

    public IEnumerable<DcBranch> Branches(BehaviorContext context, Component c) =>
        context.Branch(c, "пьезо", "+", "-", "R", context.Parameter(c, "resistanceOhms"));

    public ComponentSignal Observe(BehaviorContext context, Component c)
    {
        if (context.PulseFrequency(c, "+") is not { } frequency)
            return new(Active: context.Powered(c, "+", "-"));

        var minimum = context.Parameter(c, "minimumVolts");
        var active = context.PhaseCurrents(c).Any(branch => branch.Voltage >= minimum);
        return new(Active: active, Text: active ? $"{frequency:0} Гц" : null, ToneFrequencyHz: active ? frequency : null);
    }
}
