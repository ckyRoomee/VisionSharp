using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Operators;

/// <summary>
/// Detects contours in a binarized image using boundary tracing.
/// Reports contour bounding boxes, perimeters, areas, and circularity.
/// </summary>
public sealed class ContourDetectorOperator : OperatorBase
{
    public override string Name => "ContourDetector";

    public int MinPerimeter { get; set; } = 10;
    public int MaxPerimeter { get; set; } = int.MaxValue;
    public double MinCircularity { get; set; } = 0;
    public double MaxCircularity { get; set; } = 1.0;
    public int MaxContourCount { get; set; } = int.MaxValue;

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var binary = context.Get<VsImage>("thresholded_image") ?? image.ToGrayscale();
        var w = binary.Width;
        var h = binary.Height;
        var visited = new bool[w * h];

        var contours = new List<ContourInfo>();

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (visited[y * w + x] || binary.Data[y * w + x] == 0) continue;
                if (!IsBorderPixel(binary, x, y)) continue;

                var contour = TraceBoundary(binary, visited, x, y);
                if (contour.Points.Count < 3) continue;

                var perimeter = contour.Points.Count;
                var area = ComputeContourArea(contour.Points);
                var circularity = perimeter > 0 ? 4 * Math.PI * area / (perimeter * (double)perimeter) : 0;

                if (perimeter >= MinPerimeter && perimeter <= MaxPerimeter
                    && circularity >= MinCircularity && circularity <= MaxCircularity)
                {
                    contour = contour with
                    {
                        Area = area,
                        Perimeter = perimeter,
                        Circularity = circularity
                    };
                    contours.Add(contour);
                }
            }
        }

        var regions = contours.Select(c => new Region(
            c.BoundingBox.X, c.BoundingBox.Y, c.BoundingBox.Width, c.BoundingBox.Height,
            Score: c.Circularity, Label: "contour")).ToList();

        var contourData = contours.Select(c => new Dictionary<string, object>
        {
            ["perimeter"] = c.Perimeter,
            ["area"] = c.Area,
            ["circularity"] = c.Circularity
        }).ToList();

        context.Set("contours", contours);
        context.Set("contour_count", contours.Count);

        var pass = contours.Count <= MaxContourCount;
        return pass ? Pass(regions) : Fail(regions);
    }

    private static bool IsBorderPixel(VsImage img, int x, int y)
    {
        if (img.Data[y * img.Width + x] == 0) return false;
        if (x == 0 || y == 0 || x == img.Width - 1 || y == img.Height - 1) return true;

        ReadOnlySpan<(int Dx, int Dy)> dirs = [(-1, 0), (1, 0), (0, -1), (0, 1)];
        foreach (var (dx, dy) in dirs)
        {
            if (img.Data[(y + dy) * img.Width + (x + dx)] == 0) return true;
        }
        return false;
    }

    private static ContourInfo TraceBoundary(VsImage img, bool[] visited, int startX, int startY)
    {
        // 8-connectivity Moore boundary tracing
        ReadOnlySpan<(int Dx, int Dy)> dirs =
        [
            (1, 0), (1, 1), (0, 1), (-1, 1),
            (-1, 0), (-1, -1), (0, -1), (1, -1)
        ];

        var points = new List<(int X, int Y)>();
        var w = img.Width;
        var h = img.Height;

        int cx = startX, cy = startY;
        var dir = 0; // start looking right

        int minX = startX, maxX = startX, minY = startY, maxY = startY;

        var maxSteps = w * h; // safety limit
        var steps = 0;

        do
        {
            points.Add((cx, cy));
            visited[cy * w + cx] = true;
            minX = Math.Min(minX, cx);
            maxX = Math.Max(maxX, cx);
            minY = Math.Min(minY, cy);
            maxY = Math.Max(maxY, cy);

            // Search for next boundary pixel
            var startDir = (dir + 5) % 8; // backtrack
            var found = false;
            for (var i = 0; i < 8; i++)
            {
                var d = (startDir + i) % 8;
                var nx = cx + dirs[d].Dx;
                var ny = cy + dirs[d].Dy;

                if (nx >= 0 && nx < w && ny >= 0 && ny < h && img.Data[ny * w + nx] != 0)
                {
                    cx = nx;
                    cy = ny;
                    dir = d;
                    found = true;
                    break;
                }
            }

            if (!found) break;
            steps++;
        } while ((cx != startX || cy != startY) && steps < maxSteps);

        var bbox = new Region(minX, minY, maxX - minX + 1, maxY - minY + 1);

        return new ContourInfo
        {
            Points = points,
            BoundingBox = bbox
        };
    }

    private static double ComputeContourArea(List<(int X, int Y)> points)
    {
        // Shoelace formula
        double area = 0;
        var n = points.Count;
        for (var i = 0; i < n; i++)
        {
            var j = (i + 1) % n;
            area += points[i].X * (double)points[j].Y;
            area -= points[j].X * (double)points[i].Y;
        }
        return Math.Abs(area) / 2.0;
    }
}

public sealed record ContourInfo
{
    public List<(int X, int Y)> Points { get; init; } = [];
    public Region BoundingBox { get; init; }
    public int Perimeter { get; init; }
    public double Area { get; init; }
    public double Circularity { get; init; }
}
