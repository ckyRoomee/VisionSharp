using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;
using VisionSharp.Geometry;

namespace VisionSharp.PatMax;

/// <summary>
/// Pipeline operator that wraps ShapeModel for use in inspection pipelines.
/// Can create a CoordinateSystem (fixture) from the match result.
/// </summary>
public sealed class ShapeMatchOperator : OperatorBase
{
    public override string Name => "ShapeMatch";

    public ShapeModel Model { get; set; } = new();
    public ShapeSearchParams SearchParams { get; set; } = new();
    public bool CreateFixture { get; set; } = true;
    public string FixtureName { get; set; } = "PatMaxFixture";

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        if (!Model.IsTrained)
            return Fail([], new Dictionary<string, object> { ["error"] = "Model not trained" });

        var matches = Model.Search(image, SearchParams);

        if (matches.Count == 0)
            return Fail([]);

        var best = matches[0];

        if (CreateFixture)
        {
            var fixture = CoordinateSystem.FromPatternMatch(
                FixtureName, best.Position, best.AngleDeg * Math.PI / 180);
            context.Set("fixture", fixture);
            context.Set("patmax_fixture", fixture);
        }

        context.Set("patmax_matches", matches);
        context.Set("patmax_best", best);
        context.Set("patmax_score", best.Score);
        context.Set("patmax_angle", best.AngleDeg);
        context.Set("patmax_scale", best.Scale);

        var regions = matches.Select(m => new Region(
            (int)m.Position.X, (int)m.Position.Y, 1, 1,
            m.Score, "patmax")).ToList();

        return Pass(regions);
    }
}
