namespace VisionSharp.Core.Models;

/// <summary>
/// Lightweight image container that wraps raw pixel data without depending on any specific imaging library.
/// </summary>
public sealed class VsImage
{
    public int Width { get; }
    public int Height { get; }
    public int Channels { get; }
    public byte[] Data { get; }

    public VsImage(int width, int height, int channels, byte[] data)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (channels is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(channels));
        if (data.Length != width * height * channels)
            throw new ArgumentException($"Data length {data.Length} does not match {width}x{height}x{channels}.");

        Width = width;
        Height = height;
        Channels = channels;
        Data = data;
    }

    public VsImage Clone() => new(Width, Height, Channels, (byte[])Data.Clone());

    public byte GetPixel(int x, int y, int channel = 0)
    {
        var index = (y * Width + x) * Channels + channel;
        return Data[index];
    }

    public void SetPixel(int x, int y, int channel, byte value)
    {
        var index = (y * Width + x) * Channels + channel;
        Data[index] = value;
    }

    /// <summary>
    /// Creates a grayscale image from this image. If already single-channel, returns a clone.
    /// Uses standard luminance weights: 0.299R + 0.587G + 0.114B
    /// </summary>
    public VsImage ToGrayscale()
    {
        if (Channels == 1) return Clone();

        var gray = new byte[Width * Height];
        for (var i = 0; i < Width * Height; i++)
        {
            var offset = i * Channels;
            // Assume BGR order (common in industrial cameras)
            var b = Data[offset];
            var g = Data[offset + 1];
            var r = Data[offset + 2];
            gray[i] = (byte)(0.299 * r + 0.587 * g + 0.114 * b);
        }
        return new VsImage(Width, Height, 1, gray);
    }

    /// <summary>
    /// Extracts a rectangular region of interest.
    /// </summary>
    public VsImage Crop(int x, int y, int cropWidth, int cropHeight)
    {
        if (x < 0 || y < 0 || x + cropWidth > Width || y + cropHeight > Height)
            throw new ArgumentOutOfRangeException("Crop region exceeds image bounds.");

        var cropped = new byte[cropWidth * cropHeight * Channels];
        for (var row = 0; row < cropHeight; row++)
        {
            var srcOffset = ((y + row) * Width + x) * Channels;
            var dstOffset = row * cropWidth * Channels;
            Array.Copy(Data, srcOffset, cropped, dstOffset, cropWidth * Channels);
        }
        return new VsImage(cropWidth, cropHeight, Channels, cropped);
    }
}
