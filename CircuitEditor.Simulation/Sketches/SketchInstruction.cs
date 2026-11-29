namespace CircuitEditor.Simulation.Sketches;

internal readonly record struct SketchInstruction(SketchOperation Operation, string Pin = "", long Value = 0,
    int Target = 0, SketchExpression? Expression = null, Guid Device = default, string Text = "",
    SketchExpression? Duration = null, CircuitEditor.Core.Code.CppToken? Source = null);
