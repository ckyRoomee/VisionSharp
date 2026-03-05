namespace VisionSharp.Core.Models;

/// <summary>
/// Represents a rectangular region in an image, typically used for detection results.
/// </summary>
public readonly record struct Region(int X, int Y, int Width, int Height, double Score = 1.0, string Label = "")
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public int Area => Width * Height;
    public (int X, int Y) Center => (X + Width / 2, Y + Height / 2);

    /// <summary>
    /// Calculates the Intersection over Union (IoU) with another region.
    /// </summary>
    public double IoU(Region other)
    {
        var x1 = Math.Max(X, other.X);
        var y1 = Math.Max(Y, other.Y);
        var x2 = Math.Min(Right, other.Right);
        var y2 = Math.Min(Bottom, other.Bottom);

        if (x2 <= x1 || y2 <= y1) return 0;

        var intersection = (x2 - x1) * (y2 - y1);
        var union = Area + other.Area - intersection;
        return union == 0 ? 0 : (double)intersection / union;
    }

    public bool Contains(int px, int py) => px >= X && px < Right && py >= Y && py < Bottom;
}
