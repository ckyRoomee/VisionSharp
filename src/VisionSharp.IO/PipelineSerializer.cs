using System.Text.Json;
using System.Text.Json.Serialization;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.IO;

/// <summary>
/// Serializes and deserializes pipeline results and inspection data to/from JSON.
/// </summary>
public static class PipelineSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string SerializeResult(PipelineResult result)
    {
        var dto = new PipelineResultDto
        {
            IsPass = result.IsPass,
            TotalElapsedMs = result.TotalElapsed.TotalMilliseconds,
            Operators = result.Results.Select(r => new OperatorResultDto
            {
                Name = r.OperatorName,
                IsPass = r.IsPass,
                ElapsedMs = r.Elapsed.TotalMilliseconds,
                Regions = r.Regions.Select(reg => new RegionDto
                {
                    X = reg.X, Y = reg.Y, Width = reg.Width, Height = reg.Height,
                    Score = reg.Score, Label = reg.Label
                }).ToList(),
                Metadata = r.Metadata.ToDictionary(kv => kv.Key, kv => kv.Value)
            }).ToList()
        };

        return JsonSerializer.Serialize(dto, Options);
    }

    public static void SaveResult(PipelineResult result, string path)
    {
        File.WriteAllText(path, SerializeResult(result));
    }

    public static PipelineResultDto? LoadResult(string path)
    {
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<PipelineResultDto>(json, Options);
    }
}

public sealed class PipelineResultDto
{
    public bool IsPass { get; set; }
    public double TotalElapsedMs { get; set; }
    public List<OperatorResultDto> Operators { get; set; } = [];
}

public sealed class OperatorResultDto
{
    public string Name { get; set; } = "";
    public bool IsPass { get; set; }
    public double ElapsedMs { get; set; }
    public List<RegionDto> Regions { get; set; } = [];
    public Dictionary<string, object> Metadata { get; set; } = [];
}

public sealed class RegionDto
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public double Score { get; set; }
    public string Label { get; set; } = "";
}
