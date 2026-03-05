namespace VisionSharp.Geometry;

/// <summary>
/// 2D point with sub-pixel precision.
/// </summary>
public readonly record struct Point2D(double X, double Y)
{
    public double DistanceTo(Point2D other) =>
        Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y));

    public Point2D Offset(double dx, double dy) => new(X + dx, Y + dy);

    public static Point2D operator +(Point2D a, Point2D b) => new(a.X + b.X, a.Y + b.Y);
    public static Point2D operator -(Point2D a, Point2D b) => new(a.X - b.X, a.Y - b.Y);
    public static Point2D operator *(Point2D p, double s) => new(p.X * s, p.Y * s);
}

/// <summary>
/// 2D line defined by point + direction, or by the equation ax + by + c = 0.
/// </summary>
public sealed class Line2D
{
    public double A { get; }
    public double B { get; }
    public double C { get; }

    public Line2D(double a, double b, double c)
    {
        var norm = Math.Sqrt(a * a + b * b);
        if (norm < 1e-15) throw new ArgumentException("Invalid line coefficients.");
        A = a / norm; B = b / norm; C = c / norm;
    }

    public static Line2D FromTwoPoints(Point2D p1, Point2D p2)
    {
        var a = p2.Y - p1.Y;
        var b = p1.X - p2.X;
        var c = -(a * p1.X + b * p1.Y);
        return new Line2D(a, b, c);
    }

    public static Line2D FromPointAngle(Point2D point, double angleRad)
    {
        var a = Math.Sin(angleRad);
        var b = -Math.Cos(angleRad);
        var c = -(a * point.X + b * point.Y);
        return new Line2D(a, b, c);
    }

    public double DistanceTo(Point2D point) => Math.Abs(A * point.X + B * point.Y + C);

    public double SignedDistanceTo(Point2D point) => A * point.X + B * point.Y + C;

    public Point2D ProjectPoint(Point2D point)
    {
        var d = A * point.X + B * point.Y + C;
        return new Point2D(point.X - A * d, point.Y - B * d);
    }

    public double AngleRad => Math.Atan2(A, -B);
    public double AngleDeg => AngleRad * 180 / Math.PI;

    public Point2D? IntersectWith(Line2D other)
    {
        var det = A * other.B - other.A * B;
        if (Math.Abs(det) < 1e-12) return null; // parallel
        var x = (B * other.C - other.B * C) / det;
        var y = (other.A * C - A * other.C) / det;
        return new Point2D(x, y);
    }
}

/// <summary>
/// 2D circle defined by center and radius.
/// </summary>
public sealed class Circle2D
{
    public Point2D Center { get; }
    public double Radius { get; }

    public Circle2D(Point2D center, double radius)
    {
        if (radius <= 0) throw new ArgumentOutOfRangeException(nameof(radius));
        Center = center;
        Radius = radius;
    }

    public double DistanceTo(Point2D point) => Math.Abs(Center.DistanceTo(point) - Radius);
    public bool Contains(Point2D point) => Center.DistanceTo(point) <= Radius;
    public double Circumference => 2 * Math.PI * Radius;
    public double Area => Math.PI * Radius * Radius;

    public Point2D PointAtAngle(double angleRad) =>
        new(Center.X + Radius * Math.Cos(angleRad), Center.Y + Radius * Math.Sin(angleRad));
}

/// <summary>
/// 2D line segment between two endpoints.
/// </summary>
public readonly record struct Segment2D(Point2D Start, Point2D End)
{
    public double Length => Start.DistanceTo(End);
    public Point2D MidPoint => new((Start.X + End.X) / 2, (Start.Y + End.Y) / 2);

    public double AngleRad => Math.Atan2(End.Y - Start.Y, End.X - Start.X);
    public double AngleDeg => AngleRad * 180 / Math.PI;

    public Line2D ToLine() => Line2D.FromTwoPoints(Start, End);
}
