using System.Collections.Concurrent;
using VisionSharp.Core.Pipeline;
using VisionSharp.Dashboard.Models;

namespace VisionSharp.Dashboard.Services;

/// <summary>
/// Thread-safe in-memory store for inspection results. Provides statistics and trend data.
/// </summary>
public sealed class InspectionStore
{
    private readonly ConcurrentQueue<InspectionRecord> _records = new();
    private int _totalCount;
    private int _passCount;
    public int MaxRecords { get; set; } = 10000;

    public void Add(InspectionRecord record)
    {
        _records.Enqueue(record);
        Interlocked.Increment(ref _totalCount);
        if (record.IsPass) Interlocked.Increment(ref _passCount);

        while (_records.Count > MaxRecords)
            _records.TryDequeue(out _);
    }

    public void AddFromPipelineResult(PipelineResult result)
    {
        var defects = result.Results
            .Where(r => !r.IsPass)
            .SelectMany(r => r.Regions)
            .Select(r => new DefectRecord
            {
                X = r.X, Y = r.Y, Width = r.Width, Height = r.Height,
                Score = r.Score, Label = r.Label
            })
            .ToList();

        var record = new InspectionRecord
        {
            IsPass = result.IsPass,
            TotalElapsedMs = result.TotalElapsed.TotalMilliseconds,
            DefectCount = defects.Count,
            Defects = defects,
            Operators = result.Results.Select(r => new OperatorRecord
            {
                Name = r.OperatorName,
                IsPass = r.IsPass,
                ElapsedMs = r.Elapsed.TotalMilliseconds,
                Metadata = r.Metadata.ToDictionary(kv => kv.Key, kv => kv.Value)
            }).ToList()
        };

        Add(record);
    }

    public IReadOnlyList<InspectionRecord> GetRecent(int count = 50)
    {
        return _records.Reverse().Take(count).ToList();
    }

    public DashboardStats GetStats()
    {
        var records = _records.ToArray();
        var total = records.Length;
        var pass = records.Count(r => r.IsPass);
        var fail = total - pass;

        var defectDist = records
            .SelectMany(r => r.Defects)
            .GroupBy(d => string.IsNullOrEmpty(d.Label) ? "unknown" : d.Label)
            .ToDictionary(g => g.Key, g => g.Count());

        var hourlyTrend = records
            .GroupBy(r => r.Timestamp.ToString("yyyy-MM-dd HH:00"))
            .OrderBy(g => g.Key)
            .TakeLast(24)
            .Select(g => new YieldTrend
            {
                Hour = g.Key,
                Total = g.Count(),
                Pass = g.Count(r => r.IsPass),
                YieldRate = g.Count() > 0 ? 100.0 * g.Count(r => r.IsPass) / g.Count() : 0
            })
            .ToList();

        return new DashboardStats
        {
            TotalInspections = total,
            PassCount = pass,
            FailCount = fail,
            YieldRate = total > 0 ? 100.0 * pass / total : 0,
            AvgCycleTimeMs = total > 0 ? records.Average(r => r.TotalElapsedMs) : 0,
            DefectDistribution = defectDist,
            HourlyTrend = hourlyTrend
        };
    }
}
