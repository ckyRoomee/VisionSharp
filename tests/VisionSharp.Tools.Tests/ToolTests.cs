using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;
using VisionSharp.Geometry;
using VisionSharp.Tools;

namespace VisionSharp.Tools.Tests;

public class ToolTests
{
    private static VsImage CreateImageWithEdge(int w = 200, int h = 200, int edgeX = 100)
    {
        var data = new byte[w * h];
        for (var y = 0; y < h; y++)
            for (var x = edgeX; x < w; x++)
                data[y * w + x] = 200;
        return new VsImage(w, h, 1, data);
    }

    // --- CaliperTool ---

    [Fact]
    public void Caliper_FindsVerticalEdge()
    {
        var image = CreateImageWithEdge(200, 200, 100);
        var caliper = new CaliperTool
        {
            Center = new Point2D(100, 100),
            SearchAngleDeg = 0, // search right
            SearchLength = 100,
            ContrastThreshold = 10,
            Polarity = EdgePolarity.DarkToLight
        };
        var ctx = new PipelineContext();

        var result = caliper.Execute(image, ctx);

        Assert.True(result.IsPass);
        var edges = ctx.Get<List<CaliperEdge>>("caliper_edges");
        Assert.NotNull(edges);
        Assert.True(edges.Count > 0, "Should find at least one edge");
    }

    [Fact]
    public void Caliper_RespectsPolarity()
    {
        var image = CreateImageWithEdge(200, 200, 100);
        var caliper = new CaliperTool
        {
            Center = new Point2D(100, 100),
            SearchAngleDeg = 0,
            SearchLength = 100,
            ContrastThreshold = 10,
            Polarity = EdgePolarity.LightToDark
        };
        var ctx = new PipelineContext();

        caliper.Execute(image, ctx);

        var edges = ctx.Get<List<CaliperEdge>>("caliper_edges");
        Assert.NotNull(edges);
        // DarkToLight edge should not be found with LightToDark polarity
        Assert.Empty(edges);
    }

    [Fact]
    public void Caliper_NoEdge_ReturnsFail()
    {
        var image = new VsImage(100, 100, 1, new byte[100 * 100]); // uniform
        var caliper = new CaliperTool
        {
            Center = new Point2D(50, 50),
            SearchAngleDeg = 0,
            SearchLength = 80,
            ContrastThreshold = 10
        };
        var ctx = new PipelineContext();

        var result = caliper.Execute(image, ctx);

        Assert.False(result.IsPass);
    }

    [Fact]
    public void Caliper_WithFixture()
    {
        var image = CreateImageWithEdge(200, 200, 100);
        var fixture = new CoordinateSystem("fix", new Point2D(100, 100));

        var caliper = new CaliperTool
        {
            Center = new Point2D(0, 0), // local coords = fixture origin
            SearchAngleDeg = 0,
            SearchLength = 100,
            ContrastThreshold = 10,
            Fixture = fixture
        };
        var ctx = new PipelineContext();

        var result = caliper.Execute(image, ctx);

        Assert.True(result.IsPass);
    }

    // --- LineFindTool ---

    [Fact]
    public void LineFind_FindsVerticalEdge()
    {
        var image = CreateImageWithEdge(200, 200, 100);
        var tool = new LineFindTool
        {
            StartPoint = new Point2D(100, 20),
            EndPoint = new Point2D(100, 180),
            NumProjections = 8,
            SearchLength = 60,
            ContrastThreshold = 10,
            Polarity = EdgePolarity.Any
        };
        var ctx = new PipelineContext();

        var result = tool.Execute(image, ctx);

        Assert.True(result.IsPass);
        var foundLine = ctx.Get<Line2D>("found_line");
        Assert.NotNull(foundLine);
    }

    // --- CircleFindTool ---

    [Fact]
    public void CircleFind_FindsCircle()
    {
        // Create image with a bright circle
        var data = new byte[300 * 300];
        for (var y = 0; y < 300; y++)
        {
            for (var x = 0; x < 300; x++)
            {
                var dist = Math.Sqrt((x - 150) * (x - 150) + (y - 150) * (y - 150));
                if (dist < 80) data[y * 300 + x] = 200;
            }
        }
        var image = new VsImage(300, 300, 1, data);

        var tool = new CircleFindTool
        {
            ExpectedCenter = new Point2D(150, 150),
            ExpectedRadius = 80,
            NumProjections = 16,
            SearchLength = 40,
            ContrastThreshold = 10,
            Polarity = EdgePolarity.Any
        };
        var ctx = new PipelineContext();

        var result = tool.Execute(image, ctx);

        Assert.True(result.IsPass);
        var circle = ctx.Get<Circle2D>("found_circle");
        Assert.NotNull(circle);
        Assert.True(Math.Abs(circle.Center.X - 150) < 2, $"Center.X={circle.Center.X}");
        Assert.True(Math.Abs(circle.Center.Y - 150) < 2, $"Center.Y={circle.Center.Y}");
        Assert.True(Math.Abs(circle.Radius - 80) < 2, $"Radius={circle.Radius}");
    }
}
