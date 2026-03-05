using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Operators;

/// <summary>
/// Detects connected component blobs in a binarized image using flood-fill.
/// Reports blobs that exceed the configured area thresholds as defect regions.
/// </summary>
public sealed class BlobDetectorOperator : OperatorBase
{
    public override string Name => "BlobDetector";

    public int MinArea { get; set; } = 10;
    public int MaxArea { get; set; } = int.MaxValue;
    public int MaxDefectCount { get; set; } = 0;

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        // Prefer thresholded image from context, fall back to input
        var binary = context.Get<VsImage>("thresholded_image") ?? image.ToGrayscale();

        var width = binary.Width;
        var height = binary.Height;
        var visited = new bool[width * height];
        var blobs = new List<Region>();

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var idx = y * width + x;
                if (visited[idx] || binary.Data[idx] == 0) continue;

                var blob = FloodFill(binary, visited, x, y);
                if (blob.Area >= MinArea && blob.Area <= MaxArea)
                {
                    blobs.Add(blob);
                }
            }
        }

        context.Set("blobs", blobs);

        return blobs.Count > MaxDefectCount
            ? Fail(blobs)
            : Pass(blobs);
    }

    private static Region FloodFill(VsImage image, bool[] visited, int startX, int startY)
    {
        var width = image.Width;
        var height = image.Height;
        var queue = new Queue<(int X, int Y)>();
        queue.Enqueue((startX, startY));
        visited[startY * width + startX] = true;

        int minX = startX, maxX = startX, minY = startY, maxY = startY;
        var pixelCount = 0;

        while (queue.Count > 0)
        {
            var (cx, cy) = queue.Dequeue();
            pixelCount++;
            minX = Math.Min(minX, cx);
            maxX = Math.Max(maxX, cx);
            minY = Math.Min(minY, cy);
            maxY = Math.Max(maxY, cy);

            ReadOnlySpan<(int Dx, int Dy)> neighbors = [(0, -1), (0, 1), (-1, 0), (1, 0)];
            foreach (var (dx, dy) in neighbors)
            {
                var nx = cx + dx;
                var ny = cy + dy;
                if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;
                var nIdx = ny * width + nx;
                if (visited[nIdx] || image.Data[nIdx] == 0) continue;
                visited[nIdx] = true;
                queue.Enqueue((nx, ny));
            }
        }

        return new Region(minX, minY, maxX - minX + 1, maxY - minY + 1,
            Score: pixelCount, Label: "blob");
    }
}
