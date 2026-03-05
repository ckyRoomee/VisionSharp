using VisionSharp.Core.Models;

namespace VisionSharp.IO;

/// <summary>
/// BMP file reader/writer with zero external dependencies.
/// Supports 8-bit grayscale and 24-bit BGR images.
/// </summary>
public static class BmpCodec
{
    public static VsImage Load(string path)
    {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public static VsImage Load(Stream stream)
    {
        using var reader = new BinaryReader(stream);

        // File header (14 bytes)
        var magic = reader.ReadUInt16();
        if (magic != 0x4D42) throw new InvalidDataException("Not a BMP file.");
        reader.ReadInt32(); // file size
        reader.ReadInt32(); // reserved
        var dataOffset = reader.ReadInt32();

        // Info header
        var headerSize = reader.ReadInt32();
        var width = reader.ReadInt32();
        var height = reader.ReadInt32();
        reader.ReadInt16(); // planes
        var bitsPerPixel = reader.ReadInt16();
        var compression = reader.ReadInt32();

        if (compression != 0)
            throw new NotSupportedException("Compressed BMP not supported.");

        // Skip rest of header
        var headerRemaining = headerSize - 16; // already read 16 bytes of info header
        if (headerRemaining > 0) reader.ReadBytes(headerRemaining);

        var bottomUp = height > 0;
        height = Math.Abs(height);

        // Skip to data
        var currentPos = 14 + headerSize;

        // Read palette if 8-bit
        byte[]? palette = null;
        if (bitsPerPixel == 8)
        {
            var paletteSize = dataOffset - currentPos;
            palette = reader.ReadBytes(paletteSize);
        }
        else
        {
            var skip = dataOffset - currentPos;
            if (skip > 0) reader.ReadBytes(skip);
        }

        var channels = bitsPerPixel == 8 ? 1 : 3;
        var rowBytes = (width * (bitsPerPixel / 8) + 3) & ~3; // 4-byte aligned
        var pixelData = new byte[width * height * channels];

        for (var row = 0; row < height; row++)
        {
            var y = bottomUp ? height - 1 - row : row;
            var rowData = reader.ReadBytes(rowBytes);

            if (bitsPerPixel == 8)
            {
                if (palette != null && palette.Length >= 4)
                {
                    // Check if palette is grayscale
                    var isGrayscale = true;
                    for (var i = 0; i < Math.Min(256, palette.Length / 4) && isGrayscale; i++)
                    {
                        if (palette[i * 4] != palette[i * 4 + 1] || palette[i * 4 + 1] != palette[i * 4 + 2])
                            isGrayscale = false;
                    }

                    for (var x = 0; x < width; x++)
                    {
                        var idx = rowData[x];
                        pixelData[y * width + x] = isGrayscale ? idx : palette[idx * 4]; // B channel
                    }
                }
                else
                {
                    Array.Copy(rowData, 0, pixelData, y * width, width);
                }
            }
            else if (bitsPerPixel == 24)
            {
                for (var x = 0; x < width; x++)
                {
                    var srcIdx = x * 3;
                    var dstIdx = (y * width + x) * 3;
                    pixelData[dstIdx] = rowData[srcIdx];       // B
                    pixelData[dstIdx + 1] = rowData[srcIdx + 1]; // G
                    pixelData[dstIdx + 2] = rowData[srcIdx + 2]; // R
                }
            }
            else if (bitsPerPixel == 32)
            {
                for (var x = 0; x < width; x++)
                {
                    var srcIdx = x * 4;
                    var dstIdx = (y * width + x) * 3;
                    pixelData[dstIdx] = rowData[srcIdx];         // B
                    pixelData[dstIdx + 1] = rowData[srcIdx + 1]; // G
                    pixelData[dstIdx + 2] = rowData[srcIdx + 2]; // R
                }
            }
            else
            {
                throw new NotSupportedException($"Unsupported bits per pixel: {bitsPerPixel}");
            }
        }

        return new VsImage(width, height, channels, pixelData);
    }

    public static void Save(VsImage image, string path)
    {
        using var stream = File.Create(path);
        Save(image, stream);
    }

    public static void Save(VsImage image, Stream stream)
    {
        using var writer = new BinaryWriter(stream);

        var bpp = image.Channels == 1 ? 8 : 24;
        var rowBytes = (image.Width * (bpp / 8) + 3) & ~3;
        var paletteSize = bpp == 8 ? 256 * 4 : 0;
        var dataOffset = 14 + 40 + paletteSize;
        var dataSize = rowBytes * image.Height;

        // File header
        writer.Write((ushort)0x4D42);
        writer.Write(dataOffset + dataSize);
        writer.Write(0); // reserved
        writer.Write(dataOffset);

        // Info header (BITMAPINFOHEADER)
        writer.Write(40);
        writer.Write(image.Width);
        writer.Write(image.Height); // bottom-up
        writer.Write((short)1); // planes
        writer.Write((short)bpp);
        writer.Write(0); // no compression
        writer.Write(dataSize);
        writer.Write(2835); // x ppm (~72 dpi)
        writer.Write(2835); // y ppm
        writer.Write(bpp == 8 ? 256 : 0);
        writer.Write(0);

        // Palette for 8-bit
        if (bpp == 8)
        {
            for (var i = 0; i < 256; i++)
            {
                writer.Write((byte)i); // B
                writer.Write((byte)i); // G
                writer.Write((byte)i); // R
                writer.Write((byte)0); // reserved
            }
        }

        // Pixel data (bottom-up)
        var padding = new byte[rowBytes - image.Width * (bpp / 8)];
        for (var row = image.Height - 1; row >= 0; row--)
        {
            if (bpp == 8)
            {
                writer.Write(image.Data, row * image.Width, image.Width);
            }
            else
            {
                for (var x = 0; x < image.Width; x++)
                {
                    var idx = (row * image.Width + x) * 3;
                    writer.Write(image.Data[idx]);     // B
                    writer.Write(image.Data[idx + 1]); // G
                    writer.Write(image.Data[idx + 2]); // R
                }
            }
            if (padding.Length > 0) writer.Write(padding);
        }
    }
}
