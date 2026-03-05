using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;
using VisionSharp.Geometry;

namespace VisionSharp.Drawing;

/// <summary>
/// Draws graphics overlays on VsImage. For visualization of inspection results.
/// All drawing is done in-place on the image data.
/// Supports lines, rectangles, circles, crosses, and text-like markers.
/// </summary>
public sealed class ImageGraphics
{
    private readonly VsImage _image;

    public ImageGraphics(VsImage image)
    {
        if (image.Channels != 3)
            throw new ArgumentException("Drawing requires a 3-channel BGR image.");
        _image = image;
    }

    /// <summary>Creates a drawable copy of a grayscale image (converts to BGR).</summary>
    public static (VsImage Image, ImageGraphics Graphics) CreateDrawable(VsImage source)
    {
        byte[] data;
        if (source.Channels == 3)
        {
            data = (byte[])source.Data.Clone();
        }
        else
        {
            data = new byte[source.Width * source.Height * 3];
            for (var i = 0; i < source.Width * source.Height; i++)
            {
                var gray = source.Channels == 1 ? source.Data[i] : source.Data[i * source.Channels];
                data[i * 3] = gray;
                data[i * 3 + 1] = gray;
                data[i * 3 + 2] = gray;
            }
        }

        var image = new VsImage(source.Width, source.Height, 3, data);
        return (image, new ImageGraphics(image));
    }

    public void DrawPixel(int x, int y, byte b, byte g, byte r)
    {
        if (x < 0 || x >= _image.Width || y < 0 || y >= _image.Height) return;
        var idx = (y * _image.Width + x) * 3;
        _image.Data[idx] = b;
        _image.Data[idx + 1] = g;
        _image.Data[idx + 2] = r;
    }

    public void DrawLine(int x1, int y1, int x2, int y2, byte b, byte g, byte r, int thickness = 1)
    {
        // Bresenham's line algorithm
        var dx = Math.Abs(x2 - x1);
        var dy = Math.Abs(y2 - y1);
        var sx = x1 < x2 ? 1 : -1;
        var sy = y1 < y2 ? 1 : -1;
        var err = dx - dy;

        while (true)
        {
            DrawThickPixel(x1, y1, b, g, r, thickness);
            if (x1 == x2 && y1 == y2) break;
            var e2 = 2 * err;
            if (e2 > -dy) { err -= dy; x1 += sx; }
            if (e2 < dx) { err += dx; y1 += sy; }
        }
    }

    public void DrawLine(Point2D p1, Point2D p2, byte b, byte g, byte r, int thickness = 1) =>
        DrawLine((int)p1.X, (int)p1.Y, (int)p2.X, (int)p2.Y, b, g, r, thickness);

    public void DrawRectangle(int x, int y, int width, int height, byte b, byte g, byte r, int thickness = 1)
    {
        DrawLine(x, y, x + width, y, b, g, r, thickness);
        DrawLine(x + width, y, x + width, y + height, b, g, r, thickness);
        DrawLine(x + width, y + height, x, y + height, b, g, r, thickness);
        DrawLine(x, y + height, x, y, b, g, r, thickness);
    }

    public void DrawRegion(Region region, byte b, byte g, byte r, int thickness = 1) =>
        DrawRectangle(region.X, region.Y, region.Width, region.Height, b, g, r, thickness);

    public void DrawCircle(int cx, int cy, int radius, byte b, byte g, byte r, int thickness = 1)
    {
        // Midpoint circle algorithm
        var x = radius;
        var y = 0;
        var err = 1 - radius;

        while (x >= y)
        {
            DrawThickPixel(cx + x, cy + y, b, g, r, thickness);
            DrawThickPixel(cx - x, cy + y, b, g, r, thickness);
            DrawThickPixel(cx + x, cy - y, b, g, r, thickness);
            DrawThickPixel(cx - x, cy - y, b, g, r, thickness);
            DrawThickPixel(cx + y, cy + x, b, g, r, thickness);
            DrawThickPixel(cx - y, cy + x, b, g, r, thickness);
            DrawThickPixel(cx + y, cy - x, b, g, r, thickness);
            DrawThickPixel(cx - y, cy - x, b, g, r, thickness);

            y++;
            if (err < 0)
            {
                err += 2 * y + 1;
            }
            else
            {
                x--;
                err += 2 * (y - x) + 1;
            }
        }
    }

    public void DrawCircle(Circle2D circle, byte b, byte g, byte r, int thickness = 1) =>
        DrawCircle((int)circle.Center.X, (int)circle.Center.Y, (int)circle.Radius, b, g, r, thickness);

    public void DrawCross(int cx, int cy, int size, byte b, byte g, byte r, int thickness = 1)
    {
        DrawLine(cx - size, cy, cx + size, cy, b, g, r, thickness);
        DrawLine(cx, cy - size, cx, cy + size, b, g, r, thickness);
    }

    public void DrawCross(Point2D center, int size, byte b, byte g, byte r, int thickness = 1) =>
        DrawCross((int)center.X, (int)center.Y, size, b, g, r, thickness);

    /// <summary>
    /// Draws all defect regions from a pipeline result.
    /// Pass regions = green, Fail regions = red.
    /// </summary>
    public void DrawPipelineResult(PipelineResult result, int thickness = 2)
    {
        foreach (var opResult in result.Results)
        {
            if (opResult.IsPass)
            {
                foreach (var region in opResult.Regions)
                    DrawRegion(region, 0, 255, 0, thickness); // green
            }
            else
            {
                foreach (var region in opResult.Regions)
                    DrawRegion(region, 0, 0, 255, thickness); // red
            }
        }
    }

    private void DrawThickPixel(int cx, int cy, byte b, byte g, byte r, int thickness)
    {
        if (thickness <= 1)
        {
            DrawPixel(cx, cy, b, g, r);
            return;
        }
        var half = thickness / 2;
        for (var dy = -half; dy <= half; dy++)
            for (var dx = -half; dx <= half; dx++)
                DrawPixel(cx + dx, cy + dy, b, g, r);
    }
}
