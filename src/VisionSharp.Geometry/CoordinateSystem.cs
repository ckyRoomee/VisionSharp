namespace VisionSharp.Geometry;

/// <summary>
/// Represents a 2D coordinate system (fixturing) with translation and rotation.
/// Supports hierarchical transforms: child coordinate systems inherit parent transforms.
/// This is equivalent to VisionPro's CogFixture concept.
/// </summary>
public sealed class CoordinateSystem
{
    public string Name { get; }
    public Point2D Origin { get; private set; }
    public double RotationRad { get; private set; }
    public CoordinateSystem? Parent { get; set; }

    private double _cos, _sin;

    public CoordinateSystem(string name, Point2D origin, double rotationRad = 0, CoordinateSystem? parent = null)
    {
        Name = name;
        Parent = parent;
        SetTransform(origin, rotationRad);
    }

    public void SetTransform(Point2D origin, double rotationRad)
    {
        Origin = origin;
        RotationRad = rotationRad;
        _cos = Math.Cos(rotationRad);
        _sin = Math.Sin(rotationRad);
    }

    /// <summary>
    /// Transforms a point from this coordinate system to the root (image) coordinate system.
    /// </summary>
    public Point2D ToRoot(Point2D localPoint)
    {
        // Apply local transform
        var x = _cos * localPoint.X - _sin * localPoint.Y + Origin.X;
        var y = _sin * localPoint.X + _cos * localPoint.Y + Origin.Y;
        var worldPoint = new Point2D(x, y);

        // Chain to parent
        return Parent?.ToRoot(worldPoint) ?? worldPoint;
    }

    /// <summary>
    /// Transforms a point from root (image) coordinates to this local coordinate system.
    /// </summary>
    public Point2D FromRoot(Point2D rootPoint)
    {
        // First transform through parent chain
        var worldPoint = Parent?.FromRoot(rootPoint) ?? rootPoint;

        // Apply inverse local transform
        var dx = worldPoint.X - Origin.X;
        var dy = worldPoint.Y - Origin.Y;
        var x = _cos * dx + _sin * dy;
        var y = -_sin * dx + _cos * dy;
        return new Point2D(x, y);
    }

    /// <summary>
    /// Creates a fixturing coordinate system from a found pattern match result.
    /// This is the standard workflow: find a reference feature, then create a coordinate system from it.
    /// </summary>
    public static CoordinateSystem FromPatternMatch(string name, Point2D matchCenter, double matchAngleRad, CoordinateSystem? parent = null)
    {
        return new CoordinateSystem(name, matchCenter, matchAngleRad, parent);
    }

    /// <summary>
    /// Creates a coordinate system from two reference points (e.g., two alignment marks).
    /// The X-axis goes from point1 to point2.
    /// </summary>
    public static CoordinateSystem FromTwoPoints(string name, Point2D point1, Point2D point2, CoordinateSystem? parent = null)
    {
        var angle = Math.Atan2(point2.Y - point1.Y, point2.X - point1.X);
        return new CoordinateSystem(name, point1, angle, parent);
    }

    /// <summary>
    /// Transforms a line from this coordinate system to root coordinates.
    /// </summary>
    public Line2D TransformLine(Line2D localLine)
    {
        // Transform two points on the line
        var p1OnLine = localLine.ProjectPoint(new Point2D(0, 0));
        var dir = new Point2D(-localLine.B, localLine.A); // direction perpendicular to normal
        var p2OnLine = new Point2D(p1OnLine.X + dir.X, p1OnLine.Y + dir.Y);

        var wp1 = ToRoot(p1OnLine);
        var wp2 = ToRoot(p2OnLine);
        return Line2D.FromTwoPoints(wp1, wp2);
    }
}
