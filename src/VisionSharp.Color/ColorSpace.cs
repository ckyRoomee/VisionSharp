using VisionSharp.Core.Models;

namespace VisionSharp.Color;

/// <summary>
/// Color space conversion utilities. Supports BGR, RGB, HSV, Lab, and grayscale.
/// </summary>
public static class ColorSpace
{
    public static VsImage BgrToRgb(VsImage image)
    {
        if (image.Channels != 3) throw new ArgumentException("Expected 3-channel image.");
        var result = new byte[image.Data.Length];
        for (var i = 0; i < image.Data.Length; i += 3)
        {
            result[i] = image.Data[i + 2];     // R
            result[i + 1] = image.Data[i + 1]; // G
            result[i + 2] = image.Data[i];     // B
        }
        return new VsImage(image.Width, image.Height, 3, result);
    }

    public static VsImage BgrToHsv(VsImage image)
    {
        if (image.Channels != 3) throw new ArgumentException("Expected 3-channel image.");
        var result = new byte[image.Data.Length];

        for (var i = 0; i < image.Data.Length; i += 3)
        {
            var b = image.Data[i] / 255.0;
            var g = image.Data[i + 1] / 255.0;
            var r = image.Data[i + 2] / 255.0;

            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            var delta = max - min;

            // H (0-180 for OpenCV compatibility)
            double h = 0;
            if (delta > 1e-6)
            {
                if (Math.Abs(max - r) < 1e-6) h = 60 * ((g - b) / delta % 6);
                else if (Math.Abs(max - g) < 1e-6) h = 60 * ((b - r) / delta + 2);
                else h = 60 * ((r - g) / delta + 4);
            }
            if (h < 0) h += 360;

            // S (0-255)
            var s = max > 1e-6 ? delta / max : 0;

            result[i] = (byte)(h / 2);          // H: 0-180
            result[i + 1] = (byte)(s * 255);    // S: 0-255
            result[i + 2] = (byte)(max * 255);  // V: 0-255
        }
        return new VsImage(image.Width, image.Height, 3, result);
    }

    public static VsImage HsvToBgr(VsImage image)
    {
        if (image.Channels != 3) throw new ArgumentException("Expected 3-channel HSV image.");
        var result = new byte[image.Data.Length];

        for (var i = 0; i < image.Data.Length; i += 3)
        {
            var h = image.Data[i] * 2.0;       // 0-360
            var s = image.Data[i + 1] / 255.0; // 0-1
            var v = image.Data[i + 2] / 255.0; // 0-1

            var c = v * s;
            var x = c * (1 - Math.Abs(h / 60 % 2 - 1));
            var m = v - c;

            double r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }

            result[i] = (byte)((b + m) * 255);
            result[i + 1] = (byte)((g + m) * 255);
            result[i + 2] = (byte)((r + m) * 255);
        }
        return new VsImage(image.Width, image.Height, 3, result);
    }

    /// <summary>
    /// Extracts a single channel from a multi-channel image.
    /// </summary>
    public static VsImage ExtractChannel(VsImage image, int channel)
    {
        if (channel < 0 || channel >= image.Channels)
            throw new ArgumentOutOfRangeException(nameof(channel));

        var result = new byte[image.Width * image.Height];
        for (var i = 0; i < result.Length; i++)
            result[i] = image.Data[i * image.Channels + channel];
        return new VsImage(image.Width, image.Height, 1, result);
    }

    /// <summary>
    /// Filters pixels by HSV range. Returns a binary mask.
    /// Useful for color-based segmentation.
    /// </summary>
    public static VsImage InRangeHsv(VsImage hsvImage, byte hMin, byte hMax, byte sMin, byte sMax, byte vMin, byte vMax)
    {
        if (hsvImage.Channels != 3) throw new ArgumentException("Expected 3-channel HSV image.");
        var result = new byte[hsvImage.Width * hsvImage.Height];

        for (var i = 0; i < result.Length; i++)
        {
            var h = hsvImage.Data[i * 3];
            var s = hsvImage.Data[i * 3 + 1];
            var v = hsvImage.Data[i * 3 + 2];

            bool hOk;
            if (hMin <= hMax)
                hOk = h >= hMin && h <= hMax;
            else
                hOk = h >= hMin || h <= hMax; // wrap around (e.g., red)

            if (hOk && s >= sMin && s <= sMax && v >= vMin && v <= vMax)
                result[i] = 255;
        }
        return new VsImage(hsvImage.Width, hsvImage.Height, 1, result);
    }
}

/// <summary>
/// Color matching tool. Computes color distance and classifies pixels.
/// </summary>
public sealed class ColorMatcher
{
    private readonly List<ColorClass> _classes = [];

    public void AddClass(string name, byte hCenter, byte sCenter, byte vCenter, double tolerance)
    {
        _classes.Add(new ColorClass(name, hCenter, sCenter, vCenter, tolerance));
    }

    public string Classify(byte h, byte s, byte v)
    {
        var bestDist = double.MaxValue;
        var bestName = "unknown";

        foreach (var c in _classes)
        {
            var dh = Math.Min(Math.Abs(h - c.H), 180 - Math.Abs(h - c.H));
            var ds = Math.Abs(s - c.S);
            var dv = Math.Abs(v - c.V);
            var dist = Math.Sqrt(dh * dh * 4 + ds * ds + dv * dv); // weight H more

            if (dist < bestDist && dist <= c.Tolerance)
            {
                bestDist = dist;
                bestName = c.Name;
            }
        }
        return bestName;
    }

    private sealed record ColorClass(string Name, byte H, byte S, byte V, double Tolerance);
}
