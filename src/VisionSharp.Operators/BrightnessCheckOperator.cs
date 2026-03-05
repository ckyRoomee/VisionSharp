using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Operators;

/// <summary>
/// Validates image brightness is within an acceptable range.
/// Commonly used as a pre-check to ensure lighting conditions are correct before inspection.
/// </summary>
public sealed class BrightnessCheckOperator : OperatorBase
{
    public override string Name => "BrightnessCheck";

    public double MinBrightness { get; set; } = 30;
    public double MaxBrightness { get; set; } = 230;

    /// <summary>
    /// Optional region of interest. If null, the entire image is evaluated.
    /// </summary>
    public Region? Roi { get; set; }

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var target = Roi.HasValue
            ? image.Crop(Roi.Value.X, Roi.Value.Y, Roi.Value.Width, Roi.Value.Height)
            : image;

        var gray = target.Channels == 1 ? target : target.ToGrayscale();

        double sum = 0;
        for (var i = 0; i < gray.Data.Length; i++)
            sum += gray.Data[i];

        var mean = sum / gray.Data.Length;
        context.Set("brightness", mean);

        var pass = mean >= MinBrightness && mean <= MaxBrightness;
        var metadata = new Dictionary<string, object>
        {
            ["mean_brightness"] = mean,
            ["min"] = MinBrightness,
            ["max"] = MaxBrightness
        };

        return pass ? Pass() : Fail([], metadata);
    }
}
