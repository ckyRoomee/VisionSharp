using VisionSharp.Core.Models;

namespace VisionSharp.Calibration;

/// <summary>
/// Provides pixel-to-world coordinate mapping using affine transformation.
/// Supports calibration from known reference points (e.g., calibration plate dots).
/// </summary>
public sealed class PixelCalibration
{
    // Affine matrix: [a b tx; c d ty; 0 0 1]
    private double _a, _b, _tx;
    private double _c, _d, _ty;
    // Inverse
    private double _ia, _ib, _itx;
    private double _ic, _id, _ity;

    public bool IsCalibrated { get; private set; }

    /// <summary>
    /// Calibrates using a simple uniform scale (same scale in X and Y, no rotation).
    /// </summary>
    public void CalibrateUniform(double pixelSize)
    {
        _a = pixelSize; _b = 0; _tx = 0;
        _c = 0; _d = pixelSize; _ty = 0;
        ComputeInverse();
        IsCalibrated = true;
    }

    /// <summary>
    /// Calibrates using two known reference points.
    /// Computes scale and rotation (rigid body transformation).
    /// </summary>
    public void CalibrateFromTwoPoints(
        (double X, double Y) pixelPoint1, (double X, double Y) worldPoint1,
        (double X, double Y) pixelPoint2, (double X, double Y) worldPoint2)
    {
        var dpx = pixelPoint2.X - pixelPoint1.X;
        var dpy = pixelPoint2.Y - pixelPoint1.Y;
        var dwx = worldPoint2.X - worldPoint1.X;
        var dwy = worldPoint2.Y - worldPoint1.Y;

        var pixelDist = Math.Sqrt(dpx * dpx + dpy * dpy);
        var worldDist = Math.Sqrt(dwx * dwx + dwy * dwy);

        if (pixelDist < 1e-10 || worldDist < 1e-10)
            throw new InvalidOperationException("Reference points are too close together.");

        var scale = worldDist / pixelDist;
        var pixelAngle = Math.Atan2(dpy, dpx);
        var worldAngle = Math.Atan2(dwy, dwx);
        var rotation = worldAngle - pixelAngle;

        var cos = Math.Cos(rotation) * scale;
        var sin = Math.Sin(rotation) * scale;

        _a = cos;  _b = -sin;
        _c = sin;  _d = cos;
        _tx = worldPoint1.X - (_a * pixelPoint1.X + _b * pixelPoint1.Y);
        _ty = worldPoint1.Y - (_c * pixelPoint1.X + _d * pixelPoint1.Y);

        ComputeInverse();
        IsCalibrated = true;
    }

    /// <summary>
    /// Calibrates using N>=3 reference point pairs via least-squares affine fitting.
    /// This is the most accurate method when multiple calibration points are available.
    /// </summary>
    public void CalibrateFromPoints(
        IReadOnlyList<(double X, double Y)> pixelPoints,
        IReadOnlyList<(double X, double Y)> worldPoints)
    {
        if (pixelPoints.Count != worldPoints.Count)
            throw new ArgumentException("Point lists must have equal length.");
        if (pixelPoints.Count < 3)
            throw new ArgumentException("At least 3 point pairs are required for affine calibration.");

        var n = pixelPoints.Count;

        // Solve: [wx] = [a b tx] [px]
        //        [wy]   [c d ty] [py]
        //                        [1 ]
        // Using least squares: minimize sum of squared errors
        // Normal equations: (A^T A) x = A^T b

        // A = [px1 py1 1; px2 py2 1; ...]
        // bx = [wx1; wx2; ...]
        // by = [wy1; wy2; ...]

        double sumPx = 0, sumPy = 0, sumPxPx = 0, sumPyPy = 0, sumPxPy = 0;
        double sumPxWx = 0, sumPyWx = 0, sumWx = 0;
        double sumPxWy = 0, sumPyWy = 0, sumWy = 0;

        for (var i = 0; i < n; i++)
        {
            var (px, py) = pixelPoints[i];
            var (wx, wy) = worldPoints[i];

            sumPx += px; sumPy += py;
            sumPxPx += px * px; sumPyPy += py * py; sumPxPy += px * py;
            sumPxWx += px * wx; sumPyWx += py * wx; sumWx += wx;
            sumPxWy += px * wy; sumPyWy += py * wy; sumWy += wy;
        }

        // Solve 3x3 system for [a, b, tx] and [c, d, ty]
        // | sumPxPx  sumPxPy  sumPx | | a |   | sumPxWx |
        // | sumPxPy  sumPyPy  sumPy | | b | = | sumPyWx |
        // | sumPx    sumPy    n     | | tx|   | sumWx   |

        var coeffs = new double[3, 3]
        {
            { sumPxPx, sumPxPy, sumPx },
            { sumPxPy, sumPyPy, sumPy },
            { sumPx,   sumPy,   n }
        };

        var rhsX = new[] { sumPxWx, sumPyWx, sumWx };
        var rhsY = new[] { sumPxWy, sumPyWy, sumWy };

        var solX = SolveLinear3x3(coeffs, rhsX);
        var solY = SolveLinear3x3(coeffs, rhsY);

        _a = solX[0]; _b = solX[1]; _tx = solX[2];
        _c = solY[0]; _d = solY[1]; _ty = solY[2];

        ComputeInverse();
        IsCalibrated = true;
    }

    /// <summary>
    /// Converts pixel coordinates to world coordinates.
    /// </summary>
    public (double X, double Y) PixelToWorld(double px, double py)
    {
        EnsureCalibrated();
        return (_a * px + _b * py + _tx, _c * px + _d * py + _ty);
    }

    /// <summary>
    /// Converts world coordinates to pixel coordinates.
    /// </summary>
    public (double X, double Y) WorldToPixel(double wx, double wy)
    {
        EnsureCalibrated();
        return (_ia * wx + _ib * wy + _itx, _ic * wx + _id * wy + _ity);
    }

    /// <summary>
    /// Converts a pixel-space region to world-space dimensions.
    /// </summary>
    public (double Width, double Height) MeasureRegion(Region region)
    {
        EnsureCalibrated();
        var (x1, y1) = PixelToWorld(region.X, region.Y);
        var (x2, y2) = PixelToWorld(region.Right, region.Y);
        var (x3, y3) = PixelToWorld(region.X, region.Bottom);

        var width = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
        var height = Math.Sqrt((x3 - x1) * (x3 - x1) + (y3 - y1) * (y3 - y1));
        return (width, height);
    }

    /// <summary>
    /// Returns the calibration residual error (RMS) for the given point pairs.
    /// </summary>
    public double ComputeRmsError(
        IReadOnlyList<(double X, double Y)> pixelPoints,
        IReadOnlyList<(double X, double Y)> worldPoints)
    {
        EnsureCalibrated();
        double sumSq = 0;
        for (var i = 0; i < pixelPoints.Count; i++)
        {
            var (wx, wy) = PixelToWorld(pixelPoints[i].X, pixelPoints[i].Y);
            var dx = wx - worldPoints[i].X;
            var dy = wy - worldPoints[i].Y;
            sumSq += dx * dx + dy * dy;
        }
        return Math.Sqrt(sumSq / pixelPoints.Count);
    }

    private void ComputeInverse()
    {
        var det = _a * _d - _b * _c;
        if (Math.Abs(det) < 1e-15)
            throw new InvalidOperationException("Calibration matrix is singular.");

        _ia = _d / det;
        _ib = -_b / det;
        _ic = -_c / det;
        _id = _a / det;
        _itx = -(_ia * _tx + _ib * _ty);
        _ity = -(_ic * _tx + _id * _ty);
    }

    private void EnsureCalibrated()
    {
        if (!IsCalibrated)
            throw new InvalidOperationException("Calibration has not been performed.");
    }

    private static double[] SolveLinear3x3(double[,] m, double[] rhs)
    {
        // Gaussian elimination with partial pivoting
        var a = new double[3, 4];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++) a[i, j] = m[i, j];
            a[i, 3] = rhs[i];
        }

        for (var col = 0; col < 3; col++)
        {
            // Pivot
            var maxRow = col;
            for (var row = col + 1; row < 3; row++)
            {
                if (Math.Abs(a[row, col]) > Math.Abs(a[maxRow, col]))
                    maxRow = row;
            }
            for (var j = 0; j < 4; j++)
                (a[col, j], a[maxRow, j]) = (a[maxRow, j], a[col, j]);

            if (Math.Abs(a[col, col]) < 1e-15)
                throw new InvalidOperationException("Singular matrix in calibration.");

            for (var row = col + 1; row < 3; row++)
            {
                var factor = a[row, col] / a[col, col];
                for (var j = col; j < 4; j++)
                    a[row, j] -= factor * a[col, j];
            }
        }

        // Back substitution
        var result = new double[3];
        for (var i = 2; i >= 0; i--)
        {
            result[i] = a[i, 3];
            for (var j = i + 1; j < 3; j++)
                result[i] -= a[i, j] * result[j];
            result[i] /= a[i, i];
        }
        return result;
    }
}
