using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Operators;

/// <summary>
/// Applies Sobel edge detection and stores the edge image in context.
/// Can optionally verify that a minimum number of edge pixels exist (useful for presence checks).
/// </summary>
public sealed class EdgeDetectorOperator : OperatorBase
{
    public override string Name => "EdgeDetector";

    public byte EdgeThreshold { get; set; } = 50;
    public int MinEdgePixels { get; set; } = 0;

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        var w = gray.Width;
        var h = gray.Height;
        var edges = new byte[w * h];
        var edgeCount = 0;

        // Sobel operator
        for (var y = 1; y < h - 1; y++)
        {
            for (var x = 1; x < w - 1; x++)
            {
                var gx =
                    -gray.Data[(y - 1) * w + (x - 1)] - 2 * gray.Data[y * w + (x - 1)] - gray.Data[(y + 1) * w + (x - 1)]
                    + gray.Data[(y - 1) * w + (x + 1)] + 2 * gray.Data[y * w + (x + 1)] + gray.Data[(y + 1) * w + (x + 1)];

                var gy =
                    -gray.Data[(y - 1) * w + (x - 1)] - 2 * gray.Data[(y - 1) * w + x] - gray.Data[(y - 1) * w + (x + 1)]
                    + gray.Data[(y + 1) * w + (x - 1)] + 2 * gray.Data[(y + 1) * w + x] + gray.Data[(y + 1) * w + (x + 1)];

                var magnitude = (int)Math.Sqrt(gx * gx + gy * gy);
                var value = (byte)Math.Min(255, magnitude);
                edges[y * w + x] = value;

                if (value >= EdgeThreshold)
                    edgeCount++;
            }
        }

        var edgeImage = new VsImage(w, h, 1, edges);
        context.Set("edge_image", edgeImage);
        context.Set("edge_count", edgeCount);

        return edgeCount >= MinEdgePixels
            ? Pass()
            : Fail([], new Dictionary<string, object> { ["edge_count"] = edgeCount, ["min_required"] = MinEdgePixels });
    }
}
