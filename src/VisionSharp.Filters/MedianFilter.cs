using VisionSharp.Core.Models;

namespace VisionSharp.Filters;

/// <summary>
/// Median filter for salt-and-pepper noise removal. Preserves edges better than Gaussian.
/// </summary>
public static class MedianFilter
{
    public static VsImage Apply(VsImage image, int kernelSize = 3)
    {
        if (kernelSize % 2 == 0) kernelSize++;
        if (kernelSize < 3) kernelSize = 3;

        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        var w = gray.Width;
        var h = gray.Height;
        var half = kernelSize / 2;
        var result = new byte[w * h];
        var window = new byte[kernelSize * kernelSize];

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var idx = 0;
                for (var ky = -half; ky <= half; ky++)
                {
                    for (var kx = -half; kx <= half; kx++)
                    {
                        var sx = Math.Clamp(x + kx, 0, w - 1);
                        var sy = Math.Clamp(y + ky, 0, h - 1);
                        window[idx++] = gray.Data[sy * w + sx];
                    }
                }
                Array.Sort(window, 0, idx);
                result[y * w + x] = window[idx / 2];
            }
        }
        return new VsImage(w, h, 1, result);
    }
}
