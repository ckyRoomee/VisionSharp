using VisionSharp.Core.Models;

namespace VisionSharp.Filters;

/// <summary>
/// Gaussian blur filter. Generates a separable kernel and applies it in two passes (horizontal + vertical).
/// </summary>
public static class GaussianBlur
{
    public static VsImage Apply(VsImage image, int kernelSize = 5, double sigma = 1.0)
    {
        if (kernelSize % 2 == 0) kernelSize++;
        if (kernelSize < 3) kernelSize = 3;
        if (sigma <= 0) sigma = 0.3 * ((kernelSize - 1) * 0.5 - 1) + 0.8;

        var kernel = GenerateKernel(kernelSize, sigma);
        var gray = image.Channels == 1 ? image : image.ToGrayscale();

        var temp = ApplyHorizontal(gray, kernel);
        var result = ApplyVertical(temp, kernel);
        return result;
    }

    private static double[] GenerateKernel(int size, double sigma)
    {
        var kernel = new double[size];
        var half = size / 2;
        var s2 = 2 * sigma * sigma;
        double sum = 0;

        for (var i = 0; i < size; i++)
        {
            var x = i - half;
            kernel[i] = Math.Exp(-(x * x) / s2);
            sum += kernel[i];
        }

        for (var i = 0; i < size; i++) kernel[i] /= sum;
        return kernel;
    }

    private static VsImage ApplyHorizontal(VsImage image, double[] kernel)
    {
        var w = image.Width;
        var h = image.Height;
        var half = kernel.Length / 2;
        var result = new byte[w * h];

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                double sum = 0;
                for (var k = 0; k < kernel.Length; k++)
                {
                    var sx = Math.Clamp(x + k - half, 0, w - 1);
                    sum += image.Data[y * w + sx] * kernel[k];
                }
                result[y * w + x] = (byte)Math.Clamp(sum, 0, 255);
            }
        }
        return new VsImage(w, h, 1, result);
    }

    private static VsImage ApplyVertical(VsImage image, double[] kernel)
    {
        var w = image.Width;
        var h = image.Height;
        var half = kernel.Length / 2;
        var result = new byte[w * h];

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                double sum = 0;
                for (var k = 0; k < kernel.Length; k++)
                {
                    var sy = Math.Clamp(y + k - half, 0, h - 1);
                    sum += image.Data[sy * w + x] * kernel[k];
                }
                result[y * w + x] = (byte)Math.Clamp(sum, 0, 255);
            }
        }
        return new VsImage(w, h, 1, result);
    }
}
