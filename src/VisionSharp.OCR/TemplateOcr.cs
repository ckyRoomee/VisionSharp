using VisionSharp.Core.Models;
using VisionSharp.Filters;

namespace VisionSharp.OCR;

/// <summary>
/// Template-based OCR engine for industrial fonts (digits, simple characters).
/// Uses normalized cross-correlation against a set of trained character templates.
/// Optimized for fixed-size, high-contrast industrial text (serial numbers, lot codes, dates).
/// </summary>
public sealed class TemplateOcr
{
    private readonly Dictionary<char, byte[]> _templates = new();
    private int _charWidth;
    private int _charHeight;

    public bool IsTrained => _templates.Count > 0;
    public double MinConfidence { get; set; } = 0.5;

    /// <summary>
    /// Trains the OCR with built-in 5x7 pixel font for digits 0-9 and common characters.
    /// </summary>
    public void TrainBuiltInFont()
    {
        _charWidth = 5;
        _charHeight = 7;

        // 5x7 bitmap font for digits (each row = 5 pixels, 7 rows)
        var fontData = new Dictionary<char, byte[]>
        {
            ['0'] = [0x0E,0x11,0x13,0x15,0x19,0x11,0x0E], // 01110, 10001, 10011, 10101, 11001, 10001, 01110
            ['1'] = [0x04,0x0C,0x04,0x04,0x04,0x04,0x0E],
            ['2'] = [0x0E,0x11,0x01,0x02,0x04,0x08,0x1F],
            ['3'] = [0x0E,0x11,0x01,0x06,0x01,0x11,0x0E],
            ['4'] = [0x02,0x06,0x0A,0x12,0x1F,0x02,0x02],
            ['5'] = [0x1F,0x10,0x1E,0x01,0x01,0x11,0x0E],
            ['6'] = [0x06,0x08,0x10,0x1E,0x11,0x11,0x0E],
            ['7'] = [0x1F,0x01,0x02,0x04,0x04,0x04,0x04],
            ['8'] = [0x0E,0x11,0x11,0x0E,0x11,0x11,0x0E],
            ['9'] = [0x0E,0x11,0x11,0x0F,0x01,0x02,0x0C],
            ['A'] = [0x0E,0x11,0x11,0x1F,0x11,0x11,0x11],
            ['B'] = [0x1E,0x11,0x11,0x1E,0x11,0x11,0x1E],
            ['C'] = [0x0E,0x11,0x10,0x10,0x10,0x11,0x0E],
            ['D'] = [0x1E,0x11,0x11,0x11,0x11,0x11,0x1E],
            ['E'] = [0x1F,0x10,0x10,0x1E,0x10,0x10,0x1F],
            ['F'] = [0x1F,0x10,0x10,0x1E,0x10,0x10,0x10],
        };

        foreach (var (ch, rows) in fontData)
        {
            var template = new byte[_charWidth * _charHeight];
            for (var y = 0; y < 7; y++)
            {
                for (var x = 0; x < 5; x++)
                {
                    template[y * 5 + x] = (byte)(((rows[y] >> (4 - x)) & 1) == 1 ? 255 : 0);
                }
            }
            _templates[ch] = template;
        }
    }

    /// <summary>
    /// Trains a character from an image crop.
    /// </summary>
    public void TrainCharacter(char ch, VsImage charImage)
    {
        if (_charWidth == 0) { _charWidth = charImage.Width; _charHeight = charImage.Height; }

        var gray = charImage.Channels == 1 ? charImage : charImage.ToGrayscale();
        var resized = ResizeNearest(gray, _charWidth, _charHeight);
        _templates[ch] = resized.Data;
    }

    /// <summary>
    /// Recognizes a string of characters from an image.
    /// Expects a pre-segmented row of characters (all same height).
    /// </summary>
    public OcrResult Recognize(VsImage image, int expectedChars = 0)
    {
        if (!IsTrained) throw new InvalidOperationException("OCR not trained.");

        var gray = image.Channels == 1 ? image : image.ToGrayscale();

        // Segment characters by vertical projection
        var segments = SegmentCharacters(gray);

        if (expectedChars > 0 && segments.Count != expectedChars)
        {
            // Try uniform division
            segments.Clear();
            var charW = gray.Width / expectedChars;
            for (var i = 0; i < expectedChars; i++)
                segments.Add((i * charW, charW));
        }

        var chars = new List<OcrChar>();
        foreach (var (x, w) in segments)
        {
            var crop = gray.Crop(x, 0, Math.Min(w, gray.Width - x), gray.Height);
            var resized = ResizeNearest(crop, _charWidth, _charHeight);

            var (bestChar, bestScore) = MatchCharacter(resized.Data);
            chars.Add(new OcrChar(bestChar, bestScore, x, w));
        }

        var text = new string(chars.Select(c => c.Confidence >= MinConfidence ? c.Character : '?').ToArray());
        var avgConfidence = chars.Count > 0 ? chars.Average(c => c.Confidence) : 0;

        return new OcrResult(text, avgConfidence, chars);
    }

    private (char Char, double Score) MatchCharacter(byte[] data)
    {
        var bestChar = '?';
        var bestScore = double.MinValue;

        foreach (var (ch, template) in _templates)
        {
            var score = ComputeNcc(data, template);
            if (score > bestScore)
            {
                bestScore = score;
                bestChar = ch;
            }
        }

        return (bestChar, Math.Max(0, bestScore));
    }

    private static double ComputeNcc(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return 0;

        double sumA = 0, sumB = 0;
        for (var i = 0; i < a.Length; i++) { sumA += a[i]; sumB += b[i]; }
        var meanA = sumA / a.Length;
        var meanB = sumB / a.Length;

        double num = 0, denA = 0, denB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            var da = a[i] - meanA;
            var db = b[i] - meanB;
            num += da * db;
            denA += da * da;
            denB += db * db;
        }

        var den = Math.Sqrt(denA * denB);
        return den < 1e-6 ? 0 : num / den;
    }

    private static List<(int X, int Width)> SegmentCharacters(VsImage gray)
    {
        var w = gray.Width;
        var h = gray.Height;

        // Vertical projection
        var projection = new double[w];
        for (var x = 0; x < w; x++)
        {
            double sum = 0;
            for (var y = 0; y < h; y++) sum += gray.Data[y * w + x];
            projection[x] = sum / h;
        }

        // Find mean and threshold
        var mean = projection.Average();

        // Find character regions (runs below mean = dark = character)
        var segments = new List<(int X, int Width)>();
        var inChar = false;
        var startX = 0;

        for (var x = 0; x < w; x++)
        {
            var isDark = projection[x] < mean;
            if (isDark && !inChar)
            {
                startX = x;
                inChar = true;
            }
            else if (!isDark && inChar)
            {
                if (x - startX >= 2)
                    segments.Add((startX, x - startX));
                inChar = false;
            }
        }
        if (inChar && w - startX >= 2)
            segments.Add((startX, w - startX));

        return segments;
    }

    private static VsImage ResizeNearest(VsImage image, int newWidth, int newHeight)
    {
        var result = new byte[newWidth * newHeight];
        var scaleX = (double)image.Width / newWidth;
        var scaleY = (double)image.Height / newHeight;

        for (var y = 0; y < newHeight; y++)
        {
            for (var x = 0; x < newWidth; x++)
            {
                var sx = Math.Min((int)(x * scaleX), image.Width - 1);
                var sy = Math.Min((int)(y * scaleY), image.Height - 1);
                result[y * newWidth + x] = image.Data[sy * image.Width + sx];
            }
        }

        return new VsImage(newWidth, newHeight, 1, result);
    }
}

public sealed record OcrResult(string Text, double AverageConfidence, List<OcrChar> Characters);
public sealed record OcrChar(char Character, double Confidence, int X, int Width);
