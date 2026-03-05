using VisionSharp.Core.Models;

namespace VisionSharp.Core.Pipeline;

/// <summary>
/// Represents a single vision processing operator in the inspection pipeline.
/// </summary>
public interface IOperator
{
    string Name { get; }
    InspectionResult Execute(VsImage image, PipelineContext context);
}
