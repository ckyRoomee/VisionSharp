using VisionSharp.Core.Models;

namespace VisionSharp.Dashboard.Models;

public sealed class InspectionRecord
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..12];
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
    public bool IsPass { get; init; }
    public double TotalElapsedMs { get; init; }
    public List<OperatorRecord> Operators { get; init; } = [];
    public int DefectCount { get; init; }
    public List<DefectRecord> Defects { get; init; } = [];
}

public sealed class OperatorRecord
{
    public string Name { get; init; } = "";
    public bool IsPass { get; init; }
    public double ElapsedMs { get; init; }
    public Dictionary<string, object> Metadata { get; init; } = [];
}

public sealed class DefectRecord
{
    public int X { get; init; }
    public int Y { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public double Score { get; init; }
    public string Label { get; init; } = "";
}

public sealed class DashboardStats
{
    public int TotalInspections { get; init; }
    public int PassCount { get; init; }
    public int FailCount { get; init; }
    public double YieldRate { get; init; }
    public double AvgCycleTimeMs { get; init; }
    public Dictionary<string, int> DefectDistribution { get; init; } = [];
    public List<YieldTrend> HourlyTrend { get; init; } = [];
}

public sealed class YieldTrend
{
    public string Hour { get; init; } = "";
    public int Total { get; init; }
    public int Pass { get; init; }
    public double YieldRate { get; init; }
}
