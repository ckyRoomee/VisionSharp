using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Operators;

/// <summary>
/// Performs dimensional measurement on a binarized image by finding the bounding box
/// of foreground pixels and measuring width/height in pixels. Calibration support via PixelSize.
/// </summary>
public sealed class MeasurementOperator : OperatorBase
{
    public override string Name => "Measurement";

    /// <summary>Pixel size in real-world units (e.g., mm/pixel). Default 1.0 = pixel units.</summary>
    public double PixelSize { get; set; } = 1.0;

    public double MinWidth { get; set; } = 0;
    public double MaxWidth { get; set; } = double.MaxValue;
    public double MinHeight { get; set; } = 0;
    public double MaxHeight { get; set; } = double.MaxValue;

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var binary = context.Get<VsImage>("thresholded_image") ?? image.ToGrayscale();

        int minX = binary.Width, maxX = 0, minY = binary.Height, maxY = 0;
        var found = false;

        for (var y = 0; y < binary.Height; y++)
        {
            for (var x = 0; x < binary.Width; x++)
            {
                if (binary.Data[y * binary.Width + x] == 0) continue;
                found = true;
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
            }
        }

        if (!found)
            return Fail([], new Dictionary<string, object> { ["error"] = "No foreground pixels found" });

        var widthPx = maxX - minX + 1;
        var heightPx = maxY - minY + 1;
        var measuredWidth = widthPx * PixelSize;
        var measuredHeight = heightPx * PixelSize;

        var metadata = new Dictionary<string, object>
        {
            ["width_px"] = widthPx,
            ["height_px"] = heightPx,
            ["width"] = measuredWidth,
            ["height"] = measuredHeight,
            ["pixel_size"] = PixelSize
        };

        context.Set("measurement_width", measuredWidth);
        context.Set("measurement_height", measuredHeight);

        var region = new Region(minX, minY, widthPx, heightPx, Label: "measurement");

        var pass = measuredWidth >= MinWidth && measuredWidth <= MaxWidth
                   && measuredHeight >= MinHeight && measuredHeight <= MaxHeight;

        return pass ? Pass([region]) : Fail([region], metadata);
    }
}
