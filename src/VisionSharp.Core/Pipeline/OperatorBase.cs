using System.Diagnostics;
using VisionSharp.Core.Models;

namespace VisionSharp.Core.Pipeline;

/// <summary>
/// Base class for operators that provides timing and error handling boilerplate.
/// </summary>
public abstract class OperatorBase : IOperator
{
    public abstract string Name { get; }

    public InspectionResult Execute(VsImage image, PipelineContext context)
    {
        var sw = Stopwatch.StartNew();
        var result = Process(image, context);
        sw.Stop();
        return new InspectionResult
        {
            IsPass = result.IsPass,
            Regions = result.Regions,
            Metadata = result.Metadata,
            Elapsed = sw.Elapsed,
            OperatorName = Name
        };
    }

    protected abstract InspectionResult Process(VsImage image, PipelineContext context);

    protected static InspectionResult Pass(IReadOnlyList<Region>? regions = null) =>
        new() { IsPass = true, Regions = regions ?? [] };

    protected static InspectionResult Fail(IReadOnlyList<Region> regions,
        IReadOnlyDictionary<string, object>? metadata = null) =>
        new() { IsPass = false, Regions = regions, Metadata = metadata ?? new Dictionary<string, object>() };
}
