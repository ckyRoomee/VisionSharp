using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Operators;

/// <summary>
/// Applies binary or adaptive thresholding to produce a binarized image.
/// Stores the result in the pipeline context as "thresholded_image".
/// </summary>
public sealed class ThresholdOperator : OperatorBase
{
    public override string Name => "Threshold";

    public byte ThresholdValue { get; set; } = 128;
    public bool Invert { get; set; }

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        var result = new byte[gray.Width * gray.Height];

        for (var i = 0; i < result.Length; i++)
        {
            var pixel = gray.Data[i];
            result[i] = Invert
                ? (byte)(pixel < ThresholdValue ? 255 : 0)
                : (byte)(pixel >= ThresholdValue ? 255 : 0);
        }

        var binarized = new VsImage(gray.Width, gray.Height, 1, result);
        context.Set("thresholded_image", binarized);
        return Pass();
    }
}
