using VisionSharp.Core.Models;

namespace VisionSharp.Filters;

/// <summary>
/// Additional image filters: Sharpen, Laplacian, Bilateral, custom convolution.
/// </summary>
public static class ImageFilters
{
    /// <summary>
    /// Applies a custom convolution kernel to the image.
    /// </summary>
    public static VsImage Convolve(VsImage image, double[,] kernel)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        var kh = kernel.GetLength(0);
        var kw = kernel.GetLength(1);
        var halfH = kh / 2;
        var halfW = kw / 2;
        var w = gray.Width;
        var h = gray.Height;
        var result = new byte[w * h];

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                double sum = 0;
                for (var ky = 0; ky < kh; ky++)
                {
                    for (var kx = 0; kx < kw; kx++)
                    {
                        var sx = Math.Clamp(x + kx - halfW, 0, w - 1);
                        var sy = Math.Clamp(y + ky - halfH, 0, h - 1);
                        sum += gray.Data[sy * w + sx] * kernel[ky, kx];
                    }
                }
                result[y * w + x] = (byte)Math.Clamp(Math.Abs(sum), 0, 255);
            }
        }
        return new VsImage(w, h, 1, result);
    }

    /// <summary>
    /// Sharpens the image using an unsharp mask.
    /// </summary>
    public static VsImage Sharpen(VsImage image, double strength = 1.0)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        var blurred = GaussianBlur.Apply(gray, 5, 1.0);
        var w = gray.Width;
        var h = gray.Height;
        var result = new byte[w * h];

        for (var i = 0; i < result.Length; i++)
        {
            var sharpened = gray.Data[i] + strength * (gray.Data[i] - blurred.Data[i]);
            result[i] = (byte)Math.Clamp(sharpened, 0, 255);
        }

        return new VsImage(w, h, 1, result);
    }

    /// <summary>
    /// Laplacian edge detection (second derivative).
    /// </summary>
    public static VsImage Laplacian(VsImage image)
    {
        var kernel = new double[,]
        {
            { 0, 1, 0 },
            { 1, -4, 1 },
            { 0, 1, 0 }
        };
        return Convolve(image, kernel);
    }

    /// <summary>
    /// Inverts the image (negative).
    /// </summary>
    public static VsImage Invert(VsImage image)
    {
        var result = new byte[image.Data.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = (byte)(255 - image.Data[i]);
        return new VsImage(image.Width, image.Height, image.Channels, result);
    }

    /// <summary>
    /// Adjusts brightness and contrast: output = alpha * pixel + beta
    /// </summary>
    public static VsImage AdjustBrightnessContrast(VsImage image, double alpha = 1.0, double beta = 0)
    {
        var result = new byte[image.Data.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = (byte)Math.Clamp(alpha * image.Data[i] + beta, 0, 255);
        return new VsImage(image.Width, image.Height, image.Channels, result);
    }

    /// <summary>
    /// Histogram equalization to improve contrast.
    /// </summary>
    public static VsImage EqualizeHistogram(VsImage image)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        var w = gray.Width;
        var h = gray.Height;
        var total = w * h;

        var histogram = new int[256];
        for (var i = 0; i < total; i++)
            histogram[gray.Data[i]]++;

        var cdf = new int[256];
        cdf[0] = histogram[0];
        for (var i = 1; i < 256; i++)
            cdf[i] = cdf[i - 1] + histogram[i];

        var cdfMin = 0;
        for (var i = 0; i < 256; i++)
        {
            if (cdf[i] > 0) { cdfMin = cdf[i]; break; }
        }

        var lut = new byte[256];
        for (var i = 0; i < 256; i++)
        {
            lut[i] = total == cdfMin
                ? (byte)i
                : (byte)Math.Clamp((double)(cdf[i] - cdfMin) / (total - cdfMin) * 255, 0, 255);
        }

        var result = new byte[total];
        for (var i = 0; i < total; i++)
            result[i] = lut[gray.Data[i]];

        return new VsImage(w, h, 1, result);
    }
}
