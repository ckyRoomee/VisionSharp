using VisionSharp.Geometry;

namespace VisionSharp.Geometry.Tests;

public class GeometryTests
{
    // --- Point2D ---

    [Fact]
    public void Point2D_Distance()
    {
        var p1 = new Point2D(0, 0);
        var p2 = new Point2D(3, 4);
        Assert.Equal(5.0, p1.DistanceTo(p2), 5);
    }

    // --- Line2D ---

    [Fact]
    public void Line_FromTwoPoints()
    {
        var line = Line2D.FromTwoPoints(new Point2D(0, 0), new Point2D(10, 0));
        Assert.Equal(0, line.DistanceTo(new Point2D(5, 0)), 5);
        Assert.Equal(5, line.DistanceTo(new Point2D(5, 5)), 5);
    }

    [Fact]
    public void Line_Intersection()
    {
        var h = Line2D.FromTwoPoints(new Point2D(0, 5), new Point2D(10, 5)); // horizontal
        var v = Line2D.FromTwoPoints(new Point2D(3, 0), new Point2D(3, 10)); // vertical
        var pt = h.IntersectWith(v);

        Assert.NotNull(pt);
        Assert.Equal(3, pt.Value.X, 3);
        Assert.Equal(5, pt.Value.Y, 3);
    }

    [Fact]
    public void Line_ParallelNoIntersection()
    {
        var l1 = Line2D.FromTwoPoints(new Point2D(0, 0), new Point2D(10, 0));
        var l2 = Line2D.FromTwoPoints(new Point2D(0, 5), new Point2D(10, 5));
        Assert.Null(l1.IntersectWith(l2));
    }

    [Fact]
    public void Line_ProjectPoint()
    {
        var line = Line2D.FromTwoPoints(new Point2D(0, 0), new Point2D(10, 0));
        var proj = line.ProjectPoint(new Point2D(5, 7));
        Assert.Equal(5, proj.X, 3);
        Assert.Equal(0, proj.Y, 3);
    }

    // --- Circle2D ---

    [Fact]
    public void Circle_Properties()
    {
        var c = new Circle2D(new Point2D(10, 20), 5);
        Assert.True(c.Contains(new Point2D(12, 22)));
        Assert.False(c.Contains(new Point2D(20, 20)));
        Assert.Equal(Math.PI * 25, c.Area, 3);
    }

    [Fact]
    public void Circle_DistanceTo()
    {
        var c = new Circle2D(new Point2D(0, 0), 10);
        Assert.Equal(0, c.DistanceTo(new Point2D(10, 0)), 5);
        Assert.Equal(5, c.DistanceTo(new Point2D(15, 0)), 5);
    }

    // --- Fitting ---

    [Fact]
    public void FitLine_HorizontalPoints()
    {
        var points = new List<Point2D>();
        for (var x = 0; x < 10; x++)
            points.Add(new Point2D(x, 5));

        var (line, rms) = Fitting.FitLine(points);

        Assert.True(rms < 0.01);
        Assert.Equal(0, line.DistanceTo(new Point2D(5, 5)), 3);
    }

    [Fact]
    public void FitLine_WithNoise()
    {
        var rng = new Random(42);
        var points = new List<Point2D>();
        for (var x = 0; x < 50; x++)
            points.Add(new Point2D(x, 10 + rng.NextDouble() * 2 - 1));

        var (line, rms) = Fitting.FitLine(points);

        Assert.True(rms < 2.0, $"RMS too high: {rms}");
    }

    [Fact]
    public void FitCircle_PerfectCircle()
    {
        var points = new List<Point2D>();
        for (var i = 0; i < 36; i++)
        {
            var angle = i * Math.PI * 2 / 36;
            points.Add(new Point2D(50 + 30 * Math.Cos(angle), 50 + 30 * Math.Sin(angle)));
        }

        var (circle, rms) = Fitting.FitCircle(points);

        Assert.Equal(50, circle.Center.X, 1);
        Assert.Equal(50, circle.Center.Y, 1);
        Assert.Equal(30, circle.Radius, 1);
        Assert.True(rms < 0.1);
    }

    [Fact]
    public void FitLineRansac_WithOutliers()
    {
        var rng = new Random(42);
        var points = new List<Point2D>();
        // 80 inliers on y=10
        for (var x = 0; x < 80; x++)
            points.Add(new Point2D(x, 10 + rng.NextDouble() * 0.5));
        // 20 outliers
        for (var i = 0; i < 20; i++)
            points.Add(new Point2D(rng.Next(80), rng.Next(50)));

        var (line, rms, inliers) = Fitting.FitLineRansac(points, distanceThreshold: 2, maxIterations: 300, seed: 42);

        Assert.True(inliers >= 60, $"Expected many inliers, got {inliers}");
        Assert.True(rms < 2, $"RMS too high: {rms}");
    }

    // --- CoordinateSystem ---

    [Fact]
    public void CoordinateSystem_NoRotation_Translation()
    {
        var cs = new CoordinateSystem("test", new Point2D(100, 200));
        var world = cs.ToRoot(new Point2D(10, 20));
        Assert.Equal(110, world.X, 3);
        Assert.Equal(220, world.Y, 3);
    }

    [Fact]
    public void CoordinateSystem_90DegRotation()
    {
        var cs = new CoordinateSystem("test", new Point2D(0, 0), Math.PI / 2);
        var world = cs.ToRoot(new Point2D(10, 0));
        Assert.Equal(0, world.X, 3);
        Assert.Equal(10, world.Y, 3);
    }

    [Fact]
    public void CoordinateSystem_RoundTrip()
    {
        var cs = new CoordinateSystem("test", new Point2D(50, 30), 0.5);
        var local = new Point2D(15, 25);
        var world = cs.ToRoot(local);
        var back = cs.FromRoot(world);
        Assert.Equal(local.X, back.X, 5);
        Assert.Equal(local.Y, back.Y, 5);
    }

    [Fact]
    public void CoordinateSystem_HierarchicalTransform()
    {
        var parent = new CoordinateSystem("parent", new Point2D(100, 100));
        var child = new CoordinateSystem("child", new Point2D(50, 50), parent: parent);

        var world = child.ToRoot(new Point2D(10, 10));
        Assert.Equal(160, world.X, 3); // 100 + 50 + 10
        Assert.Equal(160, world.Y, 3);
    }

    [Fact]
    public void CoordinateSystem_FromTwoPoints()
    {
        var cs = CoordinateSystem.FromTwoPoints("test", new Point2D(0, 0), new Point2D(10, 0));
        Assert.Equal(0, cs.RotationRad, 3); // no rotation

        var cs2 = CoordinateSystem.FromTwoPoints("test2", new Point2D(0, 0), new Point2D(0, 10));
        Assert.Equal(Math.PI / 2, cs2.RotationRad, 3); // 90 degrees
    }

    // --- Segment2D ---

    [Fact]
    public void Segment_LengthAndAngle()
    {
        var seg = new Segment2D(new Point2D(0, 0), new Point2D(10, 0));
        Assert.Equal(10, seg.Length, 5);
        Assert.Equal(0, seg.AngleDeg, 5);
        Assert.Equal((5, 0), (seg.MidPoint.X, seg.MidPoint.Y));
    }
}
