using CircuitEditor.Core.Code;
using CircuitEditor.Core.Models;
using CircuitEditor.Core.Netlist;
namespace CircuitEditor.App.Services;
public sealed class CodeAnalysisService(ICodeAnalyzer analyzer,INetlistBuilder builder, IApiIntelligence? intelligence = null) : ICodeAnalysisService
{
    public Task<IReadOnlyList<CodeProblem>> AnalyzeAsync(CircuitProject snapshot,SketchDocument sketch,CancellationToken cancellationToken)=>Task.Run<IReadOnlyList<CodeProblem>>(()=>
    {
        cancellationToken.ThrowIfCancellationRequested();var nets=builder.Build(snapshot);
        var result=analyzer.Analyze(snapshot,nets,sketch);
        cancellationToken.ThrowIfCancellationRequested();
        return result.Concat(SketchStructure.Check(sketch.Text, sketch.Board, intelligence)).ToArray();
    },cancellationToken);
}
