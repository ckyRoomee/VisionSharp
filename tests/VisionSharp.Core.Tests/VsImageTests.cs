using VisionSharp.Core.Models;

namespace VisionSharp.Core.Tests;

public class VsImageTests
{
    [Fact]
    public void Constructor_ValidParams_CreatesImage()
    {
        var data = new byte[100 * 100 * 3];
        var image = new VsImage(100, 100, 3, data);

        Assert.Equal(100, image.Width);
        Assert.Equal(100, image.Height);
        Assert.Equal(3, image.Channels);
    }

    [Fact]
    public void Constructor_InvalidDataLength_Throws()
    {
        Assert.Throws<ArgumentException>(() => new VsImage(100, 100, 3, new byte[10]));
    }

    [Fact]
    public void Constructor_InvalidDimensions_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new VsImage(0, 100, 1, new byte[0]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VsImage(100, -1, 1, new byte[100]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VsImage(10, 10, 5, new byte[500]));
    }

    [Fact]
    public void GetPixel_SetPixel_RoundTrip()
    {
        var image = new VsImage(10, 10, 1, new byte[100]);
        image.SetPixel(5, 3, 0, 200);
        Assert.Equal(200, image.GetPixel(5, 3));
    }

    [Fact]
    public void Clone_CreatesIndependentCopy()
    {
        var data = new byte[100];
        data[0] = 42;
        var original = new VsImage(10, 10, 1, data);
        var clone = original.Clone();

        clone.Data[0] = 0;
        Assert.Equal(42, original.Data[0]);
    }

    [Fact]
    public void ToGrayscale_SingleChannel_ReturnsClone()
    {
        var image = new VsImage(10, 10, 1, new byte[100]);
        var gray = image.ToGrayscale();

        Assert.Equal(1, gray.Channels);
        Assert.NotSame(image.Data, gray.Data);
    }

    [Fact]
    public void ToGrayscale_BGR_ConvertsCorrectly()
    {
        // Create a 1x1 BGR image: B=0, G=0, R=255
        var data = new byte[] { 0, 0, 255 };
        var image = new VsImage(1, 1, 3, data);
        var gray = image.ToGrayscale();

        // 0.299 * 255 ≈ 76
        Assert.Equal(76, gray.Data[0]);
    }

    [Fact]
    public void Crop_ValidRegion_ReturnsCroppedImage()
    {
        var data = new byte[10 * 10];
        for (var i = 0; i < data.Length; i++) data[i] = (byte)i;
        var image = new VsImage(10, 10, 1, data);

        var cropped = image.Crop(2, 3, 5, 4);

        Assert.Equal(5, cropped.Width);
        Assert.Equal(4, cropped.Height);
        Assert.Equal(data[3 * 10 + 2], cropped.Data[0]);
    }

    [Fact]
    public void Crop_OutOfBounds_Throws()
    {
        var image = new VsImage(10, 10, 1, new byte[100]);
        Assert.Throws<ArgumentOutOfRangeException>(() => image.Crop(8, 0, 5, 5));
    }
}
