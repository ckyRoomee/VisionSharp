using VisionSharp.Core.Models;
using VisionSharp.Filters;
using VisionSharp.Geometry;

namespace VisionSharp.PatMax;

/// <summary>
/// Shape-based geometric pattern model. Extracts edge features with gradient direction,
/// enabling rotation and scale invariant matching (similar to Cognex PatMax).
///
/// Algorithm:
/// 1. Train: Extract edge points with gradient direction from template
/// 2. Search: For each candidate position/angle/scale, compute similarity score
///    by comparing gradient directions at corresponding positions
/// 3. Score: Normalized dot product of gradient vectors (1.0 = perfect match)
/// </summary>
public sealed class ShapeModel
{
    private List<ShapeFeature> _features = [];
    private int _templateWidth;
    private int _templateHeight;
    private Point2D _templateCenter;

    public bool IsTrained => _features.Count > 0;
    public int FeatureCount => _features.Count;

    /// <summary>
    /// Trains the shape model from a template image.
    /// </summary>
    public void Train(VsImage template, ShapeModelParams? modelParams = null)
    {
        var p = modelParams ?? new ShapeModelParams();
        var gray = template.Channels == 1 ? template : template.ToGrayscale();

        // Apply Gaussian blur to reduce noise
        if (p.SmoothingSigma > 0)
            gray = GaussianBlur.Apply(gray, (int)(p.SmoothingSigma * 4) | 1, p.SmoothingSigma);

        _templateWidth = gray.Width;
        _templateHeight = gray.Height;
        _templateCenter = new Point2D(gray.Width / 2.0, gray.Height / 2.0);

        // Compute gradient (Sobel)
        var w = gray.Width;
        var h = gray.Height;
        var gx = new double[w * h];
        var gy = new double[w * h];

        for (var y = 1; y < h - 1; y++)
        {
            for (var x = 1; x < w - 1; x++)
            {
                gx[y * w + x] =
                    -gray.Data[(y - 1) * w + (x - 1)] - 2.0 * gray.Data[y * w + (x - 1)] - gray.Data[(y + 1) * w + (x - 1)]
                    + gray.Data[(y - 1) * w + (x + 1)] + 2.0 * gray.Data[y * w + (x + 1)] + gray.Data[(y + 1) * w + (x + 1)];

                gy[y * w + x] =
                    -gray.Data[(y - 1) * w + (x - 1)] - 2.0 * gray.Data[(y - 1) * w + x] - gray.Data[(y - 1) * w + (x + 1)]
                    + gray.Data[(y + 1) * w + (x - 1)] + 2.0 * gray.Data[(y + 1) * w + x] + gray.Data[(y + 1) * w + (x + 1)];
            }
        }

        // Extract features above contrast threshold
        var allFeatures = new List<ShapeFeature>();
        for (var y = 1; y < h - 1; y++)
        {
            for (var x = 1; x < w - 1; x++)
            {
                var mag = Math.Sqrt(gx[y * w + x] * gx[y * w + x] + gy[y * w + x] * gy[y * w + x]);
                if (mag < p.ContrastThreshold) continue;

                var angle = Math.Atan2(gy[y * w + x], gx[y * w + x]);
                allFeatures.Add(new ShapeFeature(
                    x - _templateCenter.X,
                    y - _templateCenter.Y,
                    Math.Cos(angle),
                    Math.Sin(angle)));
            }
        }

        // Subsample if too many features
        if (allFeatures.Count > p.MaxFeatures)
        {
            var step = (double)allFeatures.Count / p.MaxFeatures;
            _features = new List<ShapeFeature>(p.MaxFeatures);
            for (var i = 0; i < p.MaxFeatures; i++)
                _features.Add(allFeatures[(int)(i * step)]);
        }
        else
        {
            _features = allFeatures;
        }
    }

    /// <summary>
    /// Searches for the trained pattern in the target image.
    /// Returns matches sorted by score (best first).
    /// </summary>
    public List<ShapeMatch> Search(VsImage image, ShapeSearchParams? searchParams = null)
    {
        if (!IsTrained) throw new InvalidOperationException("Model not trained.");

        var p = searchParams ?? new ShapeSearchParams();
        var gray = image.Channels == 1 ? image : image.ToGrayscale();

        // Compute image gradients
        var w = gray.Width;
        var h = gray.Height;
        var gx = new double[w * h];
        var gy = new double[w * h];

        for (var y = 1; y < h - 1; y++)
        {
            for (var x = 1; x < w - 1; x++)
            {
                gx[y * w + x] =
                    -gray.Data[(y - 1) * w + (x - 1)] - 2.0 * gray.Data[y * w + (x - 1)] - gray.Data[(y + 1) * w + (x - 1)]
                    + gray.Data[(y - 1) * w + (x + 1)] + 2.0 * gray.Data[y * w + (x + 1)] + gray.Data[(y + 1) * w + (x + 1)];

                gy[y * w + x] =
                    -gray.Data[(y - 1) * w + (x - 1)] - 2.0 * gray.Data[(y - 1) * w + x] - gray.Data[(y - 1) * w + (x + 1)]
                    + gray.Data[(y + 1) * w + (x - 1)] + 2.0 * gray.Data[(y + 1) * w + x] + gray.Data[(y + 1) * w + (x + 1)];
            }
        }

        var matches = new List<ShapeMatch>();
        var halfW = _templateWidth / 2 + 2;
        var halfH = _templateHeight / 2 + 2;

        // Angle search range
        var angleSteps = Math.Max(1, (int)((p.AngleMax - p.AngleMin) / p.AngleStep) + 1);
        var scaleSteps = Math.Max(1, (int)((p.ScaleMax - p.ScaleMin) / p.ScaleStep) + 1);

        // Coarse search with step
        var searchStep = Math.Max(1, p.SearchStep);

        for (var si = 0; si < scaleSteps; si++)
        {
            var scale = p.ScaleMin + si * p.ScaleStep;

            for (var ai = 0; ai < angleSteps; ai++)
            {
                var angle = (p.AngleMin + ai * p.AngleStep) * Math.PI / 180;
                var cosA = Math.Cos(angle) * scale;
                var sinA = Math.Sin(angle) * scale;

                for (var cy = halfH; cy < h - halfH; cy += searchStep)
                {
                    for (var cx = halfW; cx < w - halfW; cx += searchStep)
                    {
                        var score = ComputeScore(gx, gy, w, h, cx, cy, cosA, sinA, p.MinScore * 0.7);
                        if (score >= p.MinScore)
                        {
                            matches.Add(new ShapeMatch(
                                new Point2D(cx, cy),
                                angle * 180 / Math.PI,
                                scale,
                                score));
                        }
                    }
                }
            }
        }

        // Non-maximum suppression
        matches.Sort((a, b) => b.Score.CompareTo(a.Score));
        var result = new List<ShapeMatch>();
        foreach (var m in matches)
        {
            var tooClose = false;
            foreach (var existing in result)
            {
                if (m.Position.DistanceTo(existing.Position) < p.MinDistance)
                {
                    tooClose = true;
                    break;
                }
            }
            if (!tooClose)
            {
                result.Add(m);
                if (result.Count >= p.MaxMatches) break;
            }
        }

        return result;
    }

    private double ComputeScore(double[] gx, double[] gy, int w, int h,
        double cx, double cy, double cosA, double sinA, double earlyRejectThreshold)
    {
        double score = 0;
        var count = 0;

        for (var i = 0; i < _features.Count; i++)
        {
            var f = _features[i];

            // Transform feature position
            var sx = (int)(cx + f.Dx * cosA - f.Dy * sinA);
            var sy = (int)(cy + f.Dx * sinA + f.Dy * cosA);

            if (sx < 1 || sx >= w - 1 || sy < 1 || sy >= h - 1) continue;

            var idx = sy * w + sx;
            var imgGx = gx[idx];
            var imgGy = gy[idx];
            var imgMag = Math.Sqrt(imgGx * imgGx + imgGy * imgGy);

            if (imgMag < 1e-6) continue;

            // Rotate template gradient direction
            var rotDx = f.GradDx * cosA - f.GradDy * sinA;
            var rotDy = f.GradDx * sinA + f.GradDy * cosA;

            // Normalized dot product
            var dot = (rotDx * imgGx + rotDy * imgGy) / imgMag;
            score += dot;
            count++;

            // Early rejection
            if (count > _features.Count / 4)
            {
                var currentScore = score / count;
                if (currentScore < earlyRejectThreshold) return 0;
            }
        }

        return count > 0 ? score / count : 0;
    }
}

public readonly record struct ShapeFeature(double Dx, double Dy, double GradDx, double GradDy);

public sealed record ShapeMatch(Point2D Position, double AngleDeg, double Scale, double Score);

public sealed class ShapeModelParams
{
    public double ContrastThreshold { get; set; } = 30;
    public double SmoothingSigma { get; set; } = 1.0;
    public int MaxFeatures { get; set; } = 500;
}

public sealed class ShapeSearchParams
{
    public double AngleMin { get; set; } = 0;
    public double AngleMax { get; set; } = 0;
    public double AngleStep { get; set; } = 1;
    public double ScaleMin { get; set; } = 1.0;
    public double ScaleMax { get; set; } = 1.0;
    public double ScaleStep { get; set; } = 0.05;
    public double MinScore { get; set; } = 0.7;
    public int MaxMatches { get; set; } = 1;
    public double MinDistance { get; set; } = 20;
    public int SearchStep { get; set; } = 2;
}
