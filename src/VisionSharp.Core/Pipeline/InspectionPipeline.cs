using System.Diagnostics;
using Microsoft.Extensions.Logging;
using VisionSharp.Core.Models;

namespace VisionSharp.Core.Pipeline;

/// <summary>
/// Orchestrates a sequence of operators to perform a complete inspection.
/// Supports conditional execution, early termination, and event hooks.
/// </summary>
public sealed class InspectionPipeline
{
    private readonly List<OperatorEntry> _operators = [];
    private readonly ILogger<InspectionPipeline>? _logger;

    public event EventHandler<OperatorCompletedEventArgs>? OperatorCompleted;
    public event EventHandler<PipelineCompletedEventArgs>? PipelineCompleted;

    public bool StopOnFirstFail { get; set; } = false;

    public InspectionPipeline(ILogger<InspectionPipeline>? logger = null)
    {
        _logger = logger;
    }

    public InspectionPipeline AddOperator(IOperator op, Func<PipelineContext, bool>? condition = null)
    {
        _operators.Add(new OperatorEntry(op, condition));
        return this;
    }

    public PipelineResult Execute(VsImage image)
    {
        var context = new PipelineContext();
        var totalSw = Stopwatch.StartNew();
        var allPass = true;

        _logger?.LogInformation("Pipeline started with {Count} operators for image {W}x{H}",
            _operators.Count, image.Width, image.Height);

        foreach (var entry in _operators)
        {
            if (entry.Condition != null && !entry.Condition(context))
            {
                _logger?.LogDebug("Skipping operator {Name} (condition not met)", entry.Operator.Name);
                continue;
            }

            var sw = Stopwatch.StartNew();
            InspectionResult result;
            try
            {
                result = entry.Operator.Execute(image, context);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Operator {Name} threw an exception", entry.Operator.Name);
                result = InspectionResult.Fail(entry.Operator.Name, sw.Elapsed, [],
                    new Dictionary<string, object> { ["error"] = ex.Message });
            }
            sw.Stop();

            context.AddResult(result);

            _logger?.LogInformation("Operator {Name}: {Status} in {Ms:F1}ms",
                entry.Operator.Name, result.IsPass ? "PASS" : "FAIL", sw.Elapsed.TotalMilliseconds);

            OperatorCompleted?.Invoke(this, new OperatorCompletedEventArgs(entry.Operator.Name, result));

            if (!result.IsPass)
            {
                allPass = false;
                if (StopOnFirstFail)
                {
                    _logger?.LogWarning("Pipeline stopped early (StopOnFirstFail): {Name}", entry.Operator.Name);
                    break;
                }
            }
        }

        totalSw.Stop();
        var pipelineResult = new PipelineResult(allPass, context.Results, totalSw.Elapsed);

        _logger?.LogInformation("Pipeline completed: {Status} in {Ms:F1}ms",
            allPass ? "PASS" : "FAIL", totalSw.Elapsed.TotalMilliseconds);

        PipelineCompleted?.Invoke(this, new PipelineCompletedEventArgs(pipelineResult));
        return pipelineResult;
    }

    private sealed record OperatorEntry(IOperator Operator, Func<PipelineContext, bool>? Condition);
}

public sealed record PipelineResult(
    bool IsPass,
    IReadOnlyList<InspectionResult> Results,
    TimeSpan TotalElapsed);

public sealed class OperatorCompletedEventArgs(string operatorName, InspectionResult result) : EventArgs
{
    public string OperatorName => operatorName;
    public InspectionResult Result => result;
}

public sealed class PipelineCompletedEventArgs(PipelineResult result) : EventArgs
{
    public PipelineResult Result => result;
}
