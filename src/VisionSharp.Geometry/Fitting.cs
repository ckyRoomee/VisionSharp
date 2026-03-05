namespace VisionSharp.Geometry;

/// <summary>
/// Least-squares fitting for lines, circles, and ellipses from point data.
/// </summary>
public static class Fitting
{
    /// <summary>
    /// Fits a line to a set of points using least-squares (total least squares / PCA).
    /// </summary>
    public static (Line2D Line, double RmsError) FitLine(IReadOnlyList<Point2D> points)
    {
        if (points.Count < 2) throw new ArgumentException("At least 2 points required.");

        var n = points.Count;
        double sumX = 0, sumY = 0;
        foreach (var p in points) { sumX += p.X; sumY += p.Y; }
        var mx = sumX / n;
        var my = sumY / n;

        // Covariance matrix
        double sxx = 0, sxy = 0, syy = 0;
        foreach (var p in points)
        {
            var dx = p.X - mx;
            var dy = p.Y - my;
            sxx += dx * dx;
            sxy += dx * dy;
            syy += dy * dy;
        }

        // Eigenvector of smallest eigenvalue = normal direction
        var theta = 0.5 * Math.Atan2(2 * sxy, sxx - syy);
        // Normal is perpendicular to the principal direction
        var a = -Math.Sin(theta);
        var b = Math.Cos(theta);

        // Check which eigenvector is the minor one
        var lambda1 = sxx * Math.Cos(theta) * Math.Cos(theta) + 2 * sxy * Math.Cos(theta) * Math.Sin(theta) + syy * Math.Sin(theta) * Math.Sin(theta);
        var lambda2 = sxx * Math.Sin(theta) * Math.Sin(theta) - 2 * sxy * Math.Cos(theta) * Math.Sin(theta) + syy * Math.Cos(theta) * Math.Cos(theta);

        if (lambda1 < lambda2)
        {
            // theta direction is minor axis, its perpendicular is the line direction
            a = Math.Cos(theta);
            b = Math.Sin(theta);
        }

        var c = -(a * mx + b * my);
        var line = new Line2D(a, b, c);

        double rmsSum = 0;
        foreach (var p in points) { var d = line.DistanceTo(p); rmsSum += d * d; }
        var rms = Math.Sqrt(rmsSum / n);

        return (line, rms);
    }

    /// <summary>
    /// Fits a circle to points using algebraic least-squares (Kasa method).
    /// </summary>
    public static (Circle2D Circle, double RmsError) FitCircle(IReadOnlyList<Point2D> points)
    {
        if (points.Count < 3) throw new ArgumentException("At least 3 points required.");

        var n = points.Count;
        // Solve: x^2 + y^2 + Dx + Ey + F = 0
        // Linear system: [sum(xi^2) sum(xi*yi) sum(xi)] [D]   [-sum(xi*(xi^2+yi^2))]
        //                [sum(xi*yi) sum(yi^2) sum(yi)] [E] = [-sum(yi*(xi^2+yi^2))]
        //                [sum(xi)    sum(yi)   n      ] [F]   [-sum(xi^2+yi^2)     ]

        double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0;
        double sxr = 0, syr = 0, sr = 0;

        foreach (var p in points)
        {
            var r2 = p.X * p.X + p.Y * p.Y;
            sx += p.X; sy += p.Y;
            sxx += p.X * p.X; syy += p.Y * p.Y; sxy += p.X * p.Y;
            sxr += p.X * r2; syr += p.Y * r2; sr += r2;
        }

        var a = new double[3, 4]
        {
            { sxx, sxy, sx, -sxr },
            { sxy, syy, sy, -syr },
            { sx,  sy,  n,  -sr  }
        };

        var sol = SolveGauss3(a);
        var cx = -sol[0] / 2;
        var cy = -sol[1] / 2;
        var radius = Math.Sqrt(cx * cx + cy * cy - sol[2]);

        var circle = new Circle2D(new Point2D(cx, cy), radius);

        double rmsSum = 0;
        foreach (var p in points) { var d = circle.DistanceTo(p); rmsSum += d * d; }
        var rms = Math.Sqrt(rmsSum / n);

        return (circle, rms);
    }

    /// <summary>
    /// Fits a line with RANSAC for robustness against outliers.
    /// </summary>
    public static (Line2D Line, double RmsError, int InlierCount) FitLineRansac(
        IReadOnlyList<Point2D> points, double distanceThreshold = 2.0, int maxIterations = 200, int? seed = null)
    {
        if (points.Count < 2) throw new ArgumentException("At least 2 points required.");

        var rng = seed.HasValue ? new Random(seed.Value) : new Random();
        Line2D? bestLine = null;
        var bestInliers = new List<Point2D>();

        for (var iter = 0; iter < maxIterations; iter++)
        {
            var i1 = rng.Next(points.Count);
            int i2;
            do { i2 = rng.Next(points.Count); } while (i2 == i1);

            var candidateLine = Line2D.FromTwoPoints(points[i1], points[i2]);

            var inliers = new List<Point2D>();
            foreach (var p in points)
            {
                if (candidateLine.DistanceTo(p) <= distanceThreshold)
                    inliers.Add(p);
            }

            if (inliers.Count > bestInliers.Count)
            {
                bestInliers = inliers;
                bestLine = candidateLine;
            }
        }

        if (bestLine == null || bestInliers.Count < 2)
            return (Line2D.FromTwoPoints(points[0], points[1]), double.MaxValue, 0);

        // Refit with inliers
        var (refinedLine, rms) = FitLine(bestInliers);
        return (refinedLine, rms, bestInliers.Count);
    }

    private static double[] SolveGauss3(double[,] a)
    {
        for (var col = 0; col < 3; col++)
        {
            var maxRow = col;
            for (var row = col + 1; row < 3; row++)
                if (Math.Abs(a[row, col]) > Math.Abs(a[maxRow, col])) maxRow = row;
            for (var j = 0; j < 4; j++) (a[col, j], a[maxRow, j]) = (a[maxRow, j], a[col, j]);

            for (var row = col + 1; row < 3; row++)
            {
                var f = a[row, col] / a[col, col];
                for (var j = col; j < 4; j++) a[row, j] -= f * a[col, j];
            }
        }

        var result = new double[3];
        for (var i = 2; i >= 0; i--)
        {
            result[i] = a[i, 3];
            for (var j = i + 1; j < 3; j++) result[i] -= a[i, j] * result[j];
            result[i] /= a[i, i];
        }
        return result;
    }
}
