using VisionSharp.Core.Models;

namespace VisionSharp.Filters;

/// <summary>
/// Morphological operations: Erode, Dilate, Open (erode+dilate), Close (dilate+erode).
/// Works on grayscale images. Supports rectangular and cross-shaped structuring elements.
/// </summary>
public static class Morphology
{
    public enum StructureShape { Rectangle, Cross }

    public static VsImage Erode(VsImage image, int kernelSize = 3, StructureShape shape = StructureShape.Rectangle)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        return ApplyOp(gray, kernelSize, shape, isErode: true);
    }

    public static VsImage Dilate(VsImage image, int kernelSize = 3, StructureShape shape = StructureShape.Rectangle)
    {
        var gray = image.Channels == 1 ? image : image.ToGrayscale();
        return ApplyOp(gray, kernelSize, shape, isErode: false);
    }

    public static VsImage Open(VsImage image, int kernelSize = 3, StructureShape shape = StructureShape.Rectangle)
    {
        var eroded = Erode(image, kernelSize, shape);
        return Dilate(eroded, kernelSize, shape);
    }

    public static VsImage Close(VsImage image, int kernelSize = 3, StructureShape shape = StructureShape.Rectangle)
    {
        var dilated = Dilate(image, kernelSize, shape);
        return Erode(dilated, kernelSize, shape);
    }

    private static VsImage ApplyOp(VsImage image, int kernelSize, StructureShape shape, bool isErode)
    {
        if (kernelSize % 2 == 0) kernelSize++;
        var w = image.Width;
        var h = image.Height;
        var half = kernelSize / 2;
        var result = new byte[w * h];

        var offsets = BuildStructureOffsets(kernelSize, shape);

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                byte val = isErode ? byte.MaxValue : byte.MinValue;

                foreach (var (dx, dy) in offsets)
                {
                    var sx = Math.Clamp(x + dx, 0, w - 1);
                    var sy = Math.Clamp(y + dy, 0, h - 1);
                    var pixel = image.Data[sy * w + sx];

                    val = isErode ? Math.Min(val, pixel) : Math.Max(val, pixel);
                }

                result[y * w + x] = val;
            }
        }

        return new VsImage(w, h, 1, result);
    }

    private static List<(int Dx, int Dy)> BuildStructureOffsets(int size, StructureShape shape)
    {
        var half = size / 2;
        var offsets = new List<(int, int)>();

        for (var dy = -half; dy <= half; dy++)
        {
            for (var dx = -half; dx <= half; dx++)
            {
                if (shape == StructureShape.Cross && dx != 0 && dy != 0)
                    continue;
                offsets.Add((dx, dy));
            }
        }

        return offsets;
    }
}
