namespace VisionSharp.Core.Models;

/// <summary>
/// The result of an inspection operation, containing detected regions and metadata.
/// </summary>
public sealed class InspectionResult
{
    public bool IsPass { get; init; }
    public IReadOnlyList<Region> Regions { get; init; } = [];
    public IReadOnlyDictionary<string, object> Metadata { get; init; } = new Dictionary<string, object>();
    public TimeSpan Elapsed { get; init; }
    public string OperatorName { get; init; } = "";

    public static InspectionResult Pass(string operatorName, TimeSpan elapsed, IReadOnlyList<Region>? regions = null) =>
        new()
        {
            IsPass = true,
            OperatorName = operatorName,
            Elapsed = elapsed,
            Regions = regions ?? []
        };

    public static InspectionResult Fail(string operatorName, TimeSpan elapsed, IReadOnlyList<Region> regions,
        IReadOnlyDictionary<string, object>? metadata = null) =>
        new()
        {
            IsPass = false,
            OperatorName = operatorName,
            Elapsed = elapsed,
            Regions = regions,
            Metadata = metadata ?? new Dictionary<string, object>()
        };
}
