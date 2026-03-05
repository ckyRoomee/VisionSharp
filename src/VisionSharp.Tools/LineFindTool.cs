using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;
using VisionSharp.Geometry;

namespace VisionSharp.Tools;

/// <summary>
/// Finds a line by running multiple caliper searches perpendicular to an expected line,
/// then fitting a line through the found edge points.
/// Equivalent to VisionPro's CogFindLineTool.
/// </summary>
public sealed class LineFindTool : OperatorBase
{
    public override string Name => "LineFind";

    /// <summary>Expected line start point.</summary>
    public Point2D StartPoint { get; set; }

    /// <summary>Expected line end point.</summary>
    public Point2D EndPoint { get; set; }

    /// <summary>Number of caliper projections along the expected line.</summary>
    public int NumProjections { get; set; } = 10;

    /// <summary>Search length for each caliper (perpendicular to line).</summary>
    public double SearchLength { get; set; } = 50;

    /// <summary>Projection width for each caliper.</summary>
    public int ProjectionWidth { get; set; } = 3;

    /// <summary>Minimum contrast for edge detection.</summary>
    public double ContrastThreshold { get; set; } = 20;

    public EdgePolarity Polarity { get; set; } = EdgePolarity.Any;

    public CoordinateSystem? Fixture { get; set; }

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();

        var start = Fixture != null ? Fixture.ToRoot(StartPoint) : StartPoint;
        var end = Fixture != null ? Fixture.ToRoot(EndPoint) : EndPoint;

        var lineAngle = Math.Atan2(end.Y - start.Y, end.X - start.X);
        var searchAngle = lineAngle + Math.PI / 2; // perpendicular

        var edgePoints = new List<Point2D>();

        for (var i = 0; i < NumProjections; i++)
        {
            var t = (double)i / (NumProjections - 1);
            var cx = start.X + t * (end.X - start.X);
            var cy = start.Y + t * (end.Y - start.Y);

            var caliper = new CaliperTool
            {
                Center = new Point2D(cx, cy),
                SearchAngleDeg = searchAngle * 180 / Math.PI,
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

        if (edgePoints.Count < 2)
        {
            return Fail([], new Dictionary<string, object> { ["found_points"] = edgePoints.Count });
        }

        var (line, rms) = Fitting.FitLine(edgePoints);

        // Project start and end onto found line
        var projStart = line.ProjectPoint(start);
        var projEnd = line.ProjectPoint(end);

        context.Set("found_line", line);
        context.Set("found_line_rms", rms);
        context.Set("found_line_start", projStart);
        context.Set("found_line_end", projEnd);
        context.Set("found_line_points", edgePoints);
        context.Set("found_line_angle", line.AngleDeg);

        var metadata = new Dictionary<string, object>
        {
            ["angle_deg"] = line.AngleDeg,
            ["rms_error"] = rms,
            ["points_found"] = edgePoints.Count,
            ["points_expected"] = NumProjections
        };

        return Pass();
    }
}
