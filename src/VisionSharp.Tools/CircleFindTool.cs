using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;
using VisionSharp.Geometry;

namespace VisionSharp.Tools;

/// <summary>
/// Finds a circle by running caliper searches radially from an expected center,
/// then fitting a circle through the found edge points.
/// Equivalent to VisionPro's CogFindCircleTool.
/// </summary>
public sealed class CircleFindTool : OperatorBase
{
    public override string Name => "CircleFind";

    /// <summary>Expected center of the circle.</summary>
    public Point2D ExpectedCenter { get; set; }

    /// <summary>Expected radius of the circle.</summary>
    public double ExpectedRadius { get; set; } = 50;

    /// <summary>Number of caliper projections around the circle.</summary>
    public int NumProjections { get; set; } = 24;

    /// <summary>Search length for each caliper (radial).</summary>
    public double SearchLength { get; set; } = 30;

    public int ProjectionWidth { get; set; } = 3;
    public double ContrastThreshold { get; set; } = 20;
    public EdgePolarity Polarity { get; set; } = EdgePolarity.Any;
    public CoordinateSystem? Fixture { get; set; }

    /// <summary>Start angle in degrees for partial arc search. Default 0.</summary>
    public double StartAngleDeg { get; set; } = 0;

    /// <summary>Span angle in degrees. Default 360 (full circle).</summary>
    public double SpanAngleDeg { get; set; } = 360;

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();

        var center = Fixture != null ? Fixture.ToRoot(ExpectedCenter) : ExpectedCenter;
        var edgePoints = new List<Point2D>();

        var startRad = StartAngleDeg * Math.PI / 180;
        var spanRad = SpanAngleDeg * Math.PI / 180;

        for (var i = 0; i < NumProjections; i++)
        {
            var angle = startRad + spanRad * i / NumProjections;
            var searchCenter = new Point2D(
                center.X + ExpectedRadius * Math.Cos(angle),
                center.Y + ExpectedRadius * Math.Sin(angle));

            var caliper = new CaliperTool
            {
                Center = searchCenter,
                SearchAngleDeg = angle * 180 / Math.PI,
                SearchLength = SearchLength,
                ProjectionWidth = ProjectionWidth,
                ContrastThreshold = ContrastThreshold,
                Polarity = Polarity,
                MaxEdges = 1
            };

            var caliperCtx = new PipelineContext();
            caliper.Execute(gray, caliperCtx);

            var edges = caliperCtx.Get<List<CaliperEdge>>("caliper_edges");
            if (edges is { Count: > 0 })
                edgePoints.Add(edges[0].Position);
        }

        if (edgePoints.Count < 3)
        {
            return Fail([], new Dictionary<string, object> { ["found_points"] = edgePoints.Count });
        }

        var (circle, rms) = Fitting.FitCircle(edgePoints);

        context.Set("found_circle", circle);
        context.Set("found_circle_rms", rms);
        context.Set("found_circle_points", edgePoints);

        var metadata = new Dictionary<string, object>
        {
            ["center_x"] = circle.Center.X,
            ["center_y"] = circle.Center.Y,
            ["radius"] = circle.Radius,
            ["rms_error"] = rms,
            ["points_found"] = edgePoints.Count
        };

        var region = new Region(
            (int)(circle.Center.X - circle.Radius),
            (int)(circle.Center.Y - circle.Radius),
            (int)(circle.Radius * 2),
            (int)(circle.Radius * 2),
            Score: rms, Label: "circle");

        return Pass([region]);
    }
}
