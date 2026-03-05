using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;
using VisionSharp.Geometry;

namespace VisionSharp.Tools;

/// <summary>
/// Caliper tool for sub-pixel edge finding along a projection line.
/// Equivalent to VisionPro's CogCaliperTool.
///
/// How it works:
/// 1. Projects pixel values along a search line (defined by center, angle, length)
/// 2. Computes the 1D gradient (first derivative) of the projection profile
/// 3. Finds gradient peaks that exceed the threshold
/// 4. Applies sub-pixel interpolation (parabolic fitting) to refine edge positions
/// </summary>
public sealed class CaliperTool : OperatorBase
{
    public override string Name => "Caliper";

    /// <summary>Center of the search region.</summary>
    public Point2D Center { get; set; }

    /// <summary>Search direction angle in degrees (0 = right, 90 = down).</summary>
    public double SearchAngleDeg { get; set; }

    /// <summary>Search length in pixels (total, centered on Center).</summary>
    public double SearchLength { get; set; } = 100;

    /// <summary>Width of the projection region perpendicular to search direction (for averaging).</summary>
    public int ProjectionWidth { get; set; } = 1;

    /// <summary>Edge polarity filter.</summary>
    public EdgePolarity Polarity { get; set; } = EdgePolarity.Any;

    /// <summary>Minimum gradient magnitude to qualify as an edge.</summary>
    public double ContrastThreshold { get; set; } = 20;

    /// <summary>Number of edges to find. 0 = all.</summary>
    public int MaxEdges { get; set; } = 0;

    /// <summary>Optional coordinate system for fixturing.</summary>
    public CoordinateSystem? Fixture { get; set; }

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();

        // Compute search direction
        var angleRad = (Fixture != null)
            ? SearchAngleDeg * Math.PI / 180 + Fixture.RotationRad
            : SearchAngleDeg * Math.PI / 180;

        var center = Fixture != null ? Fixture.ToRoot(Center) : Center;

        var cosA = Math.Cos(angleRad);
        var sinA = Math.Sin(angleRad);

        // Sample the projection profile
        var halfLen = SearchLength / 2;
        var sampleCount = (int)SearchLength;
        if (sampleCount < 3) sampleCount = 3;

        var profile = new double[sampleCount];

        for (var i = 0; i < sampleCount; i++)
        {
            var t = -halfLen + i * SearchLength / (sampleCount - 1);
            var px = center.X + t * cosA;
            var py = center.Y + t * sinA;

            // Average across projection width
            double sum = 0;
            var count = 0;
            for (var w = -(ProjectionWidth / 2); w <= ProjectionWidth / 2; w++)
            {
                var sx = (int)(px - w * sinA);
                var sy = (int)(py + w * cosA);
                if (sx >= 0 && sx < gray.Width && sy >= 0 && sy < gray.Height)
                {
                    sum += gray.Data[sy * gray.Width + sx];
                    count++;
                }
            }
            profile[i] = count > 0 ? sum / count : 0;
        }

        // Compute gradient (first derivative)
        var gradient = new double[sampleCount];
        for (var i = 1; i < sampleCount - 1; i++)
            gradient[i] = (profile[i + 1] - profile[i - 1]) / 2.0;

        // Find edges (gradient peaks)
        var edges = new List<CaliperEdge>();
        for (var i = 2; i < sampleCount - 2; i++)
        {
            var g = gradient[i];
            var absG = Math.Abs(g);

            if (absG < ContrastThreshold) continue;

            // Check if it's a local maximum of |gradient|
            // Use > for left and >= for right to select the first sample in a plateau
            if (Math.Abs(gradient[i - 1]) > absG || Math.Abs(gradient[i + 1]) > absG)
                continue;
            // Skip if we're not the first in a plateau
            if (Math.Abs(gradient[i - 1]) == absG)
                continue;

            // Polarity check
            if (Polarity == EdgePolarity.DarkToLight && g < 0) continue;
            if (Polarity == EdgePolarity.LightToDark && g > 0) continue;

            // Sub-pixel refinement (parabolic interpolation)
            var subPixelOffset = 0.0;
            var denom = 2 * (2 * absG - Math.Abs(gradient[i - 1]) - Math.Abs(gradient[i + 1]));
            if (Math.Abs(denom) > 1e-6)
                subPixelOffset = (Math.Abs(gradient[i + 1]) - Math.Abs(gradient[i - 1])) / denom;

            var subPixelIndex = i + subPixelOffset;
            var t2 = -halfLen + subPixelIndex * SearchLength / (sampleCount - 1);

            var edgeX = center.X + t2 * cosA;
            var edgeY = center.Y + t2 * sinA;

            var localPos = Fixture != null
                ? Fixture.FromRoot(new Point2D(edgeX, edgeY))
                : new Point2D(edgeX, edgeY);

            edges.Add(new CaliperEdge
            {
                Position = new Point2D(edgeX, edgeY),
                LocalPosition = localPos,
                Contrast = g,
                IndexAlongSearch = subPixelIndex
            });
        }

        // Sort by position along search direction
        edges.Sort((a, b) => a.IndexAlongSearch.CompareTo(b.IndexAlongSearch));

        // Limit edges
        if (MaxEdges > 0 && edges.Count > MaxEdges)
            edges = edges.OrderByDescending(e => Math.Abs(e.Contrast)).Take(MaxEdges)
                .OrderBy(e => e.IndexAlongSearch).ToList();

        context.Set("caliper_edges", edges);
        context.Set("caliper_profile", profile);

        var regions = edges.Select(e => new Region(
            (int)e.Position.X, (int)e.Position.Y, 1, 1,
            Math.Abs(e.Contrast), "edge")).ToList();

        return edges.Count > 0 ? Pass(regions) : Fail([]);
    }
}

public sealed class CaliperEdge
{
    public Point2D Position { get; init; }
    public Point2D LocalPosition { get; init; }
    public double Contrast { get; init; }
    public double IndexAlongSearch { get; init; }
    public bool IsDarkToLight => Contrast > 0;
}

public enum EdgePolarity
{
    Any,
    DarkToLight,
    LightToDark
}
