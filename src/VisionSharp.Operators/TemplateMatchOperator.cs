using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;

namespace VisionSharp.Operators;

/// <summary>
/// Performs normalized cross-correlation (NCC) template matching.
/// Slides the template over the image and finds the best match location.
/// </summary>
public sealed class TemplateMatchOperator : OperatorBase
{
    public override string Name => "TemplateMatch";

    public VsImage? Template { get; set; }
    public double ScoreThreshold { get; set; } = 0.8;

    protected override InspectionResult Process(VsImage image, PipelineContext context)
    {
        if (Template == null)
            return Fail([], new Dictionary<string, object> { ["error"] = "Template not set" });

        var src = image.Channels == 1 ? image : image.ToGrayscale();
        var tmpl = Template.Channels == 1 ? Template : Template.ToGrayscale();

        if (tmpl.Width > src.Width || tmpl.Height > src.Height)
            return Fail([], new Dictionary<string, object> { ["error"] = "Template larger than image" });

        var bestScore = double.MinValue;
        var bestX = 0;
        var bestY = 0;

        // Precompute template mean and std
        var tmplMean = ComputeMean(tmpl.Data);
        var tmplStd = ComputeStd(tmpl.Data, tmplMean);

        if (tmplStd < 1e-6) // uniform template
            return Fail([], new Dictionary<string, object> { ["error"] = "Template has no variance" });

        var tw = tmpl.Width;
        var th = tmpl.Height;
        var tmplSize = tw * th;

        for (var sy = 0; sy <= src.Height - th; sy++)
        {
            for (var sx = 0; sx <= src.Width - tw; sx++)
            {
                var score = ComputeNcc(src, tmpl, sx, sy, tmplMean, tmplStd, tmplSize);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestX = sx;
                    bestY = sy;
                }
            }
        }

        var region = new Region(bestX, bestY, tw, th, bestScore, "match");
        context.Set("template_match_score", bestScore);
        context.Set("template_match_region", region);

        return bestScore >= ScoreThreshold
            ? Pass([region])
            : Fail([region], new Dictionary<string, object> { ["best_score"] = bestScore });
    }

    private static double ComputeNcc(VsImage src, VsImage tmpl, int sx, int sy,
        double tmplMean, double tmplStd, int tmplSize)
    {
        var sw = src.Width;
        var tw = tmpl.Width;
        var th = tmpl.Height;

        // Compute patch mean
        double patchSum = 0;
        for (var ty = 0; ty < th; ty++)
        {
            var srcRow = (sy + ty) * sw + sx;
            var tmplRow = ty * tw;
            for (var tx = 0; tx < tw; tx++)
            {
                patchSum += src.Data[srcRow + tx];
            }
        }
        var patchMean = patchSum / tmplSize;

        // Compute NCC
        double numer = 0, denomPatch = 0;
        for (var ty = 0; ty < th; ty++)
        {
            var srcRow = (sy + ty) * sw + sx;
            var tmplRow = ty * tw;
            for (var tx = 0; tx < tw; tx++)
            {
                var sp = src.Data[srcRow + tx] - patchMean;
                var tp = tmpl.Data[tmplRow + tx] - tmplMean;
                numer += sp * tp;
                denomPatch += sp * sp;
            }
        }

        var patchStd = Math.Sqrt(denomPatch / tmplSize);
        if (patchStd < 1e-6) return 0;

        return numer / (tmplSize * patchStd * tmplStd);
    }

    private static double ComputeMean(byte[] data)
    {
        double sum = 0;
        for (var i = 0; i < data.Length; i++) sum += data[i];
        return sum / data.Length;
    }

    private static double ComputeStd(byte[] data, double mean)
    {
        double sum = 0;
        for (var i = 0; i < data.Length; i++)
        {
            var d = data[i] - mean;
            sum += d * d;
        }
        return Math.Sqrt(sum / data.Length);
    }
}
