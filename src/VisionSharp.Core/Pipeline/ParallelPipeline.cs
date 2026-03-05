using System.Collections.Concurrent;
using System.Diagnostics;
using VisionSharp.Core.Models;

namespace VisionSharp.Core.Pipeline;

/// <summary>
/// Executes independent operator groups in parallel for improved throughput.
/// Operators within the same group run in parallel; groups run sequentially.
/// </summary>
public sealed class ParallelPipeline
{
    private readonly List<OperatorGroup> _groups = [];

    public bool StopOnFirstFail { get; set; } = false;

    /// <summary>Adds a group of operators that can run in parallel with each other.</summary>
    public ParallelPipeline AddParallelGroup(params IOperator[] operators)
    {
        _groups.Add(new OperatorGroup(operators.ToList(), true));
        return this;
    }

    /// <summary>Adds a single operator that runs sequentially.</summary>
    public ParallelPipeline AddSequential(IOperator op)
    {
        _groups.Add(new OperatorGroup([op], false));
        return this;
    }

    public PipelineResult Execute(VsImage image)
    {
        var context = new PipelineContext();
        var totalSw = Stopwatch.StartNew();
        var allPass = true;

        foreach (var group in _groups)
        {
            if (group.IsParallel && group.Operators.Count > 1)
            {
                var results = new ConcurrentBag<InspectionResult>();

                Parallel.ForEach(group.Operators, op =>
                {
                    var result = op.Execute(image, context);
                    results.Add(result);
                });

                foreach (var result in results)
                {
                    context.AddResult(result);
                    if (!result.IsPass) allPass = false;
                }
            }
            else
            {
                foreach (var op in group.Operators)
                {
                    var result = op.Execute(image, context);
                    context.AddResult(result);
                    if (!result.IsPass) allPass = false;
                }
            }

            if (!allPass && StopOnFirstFail) break;
        }

        totalSw.Stop();
        return new PipelineResult(allPass, context.Results, totalSw.Elapsed);
    }

    private sealed record OperatorGroup(List<IOperator> Operators, bool IsParallel);
}
