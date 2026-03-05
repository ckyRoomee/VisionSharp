using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Operators;

/// <summary>
/// Computes a 256-bin histogram of the image and performs statistical analysis.
/// Useful for exposure validation, contrast checking, and image quality assessment.
/// </summary>
public sealed class HistogramOperator : OperatorBase
{
    public override string Name => "Histogram";

    /// <summary>Minimum acceptable standard deviation (contrast check).</summary>
    public double MinStdDev { get; set; } = 0;

    /// <summary>Maximum acceptable standard deviation.</summary>
    public double MaxStdDev { get; set; } = double.MaxValue;

    /// <summary>Maximum percentage of pixels allowed to be saturated (value=255).</summary>
    public double MaxSaturationPercent { get; set; } = 100;

    /// <summary>Maximum percentage of pixels allowed to be black (value=0).</summary>
    public double MaxBlackPercent { get; set; } = 100;

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        var histogram = new int[256];
        var totalPixels = gray.Width * gray.Height;

        double sum = 0;
        for (var i = 0; i < totalPixels; i++)
        {
            var val = gray.Data[i];
            histogram[val]++;
            sum += val;
        }

        var mean = sum / totalPixels;

        double varianceSum = 0;
        for (var i = 0; i < totalPixels; i++)
        {
            var diff = gray.Data[i] - mean;
            varianceSum += diff * diff;
        }
        var stdDev = Math.Sqrt(varianceSum / totalPixels);

        // Percentiles
        var sortedCumulative = new int[256];
        sortedCumulative[0] = histogram[0];
        for (var i = 1; i < 256; i++)
            sortedCumulative[i] = sortedCumulative[i - 1] + histogram[i];

        var p5 = FindPercentile(sortedCumulative, totalPixels, 0.05);
        var p50 = FindPercentile(sortedCumulative, totalPixels, 0.50);
        var p95 = FindPercentile(sortedCumulative, totalPixels, 0.95);

        var saturationPercent = 100.0 * histogram[255] / totalPixels;
        var blackPercent = 100.0 * histogram[0] / totalPixels;

        context.Set("histogram", histogram);
        context.Set("histogram_mean", mean);
        context.Set("histogram_stddev", stdDev);
        context.Set("histogram_median", (double)p50);

        var metadata = new Dictionary<string, object>
        {
            ["mean"] = mean,
            ["stddev"] = stdDev,
            ["median"] = p50,
            ["p5"] = p5,
            ["p95"] = p95,
            ["saturation_percent"] = saturationPercent,
            ["black_percent"] = blackPercent
        };

        var pass = stdDev >= MinStdDev && stdDev <= MaxStdDev
                   && saturationPercent <= MaxSaturationPercent
                   && blackPercent <= MaxBlackPercent;

        return pass ? Pass() : Fail([], metadata);
    }

    private static int FindPercentile(int[] cumulative, int total, double percentile)
    {
        var target = (int)(total * percentile);
        for (var i = 0; i < 256; i++)
        {
            if (cumulative[i] >= target) return i;
        }
        return 255;
    }
}
