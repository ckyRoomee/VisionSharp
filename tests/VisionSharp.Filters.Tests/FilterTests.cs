using VisionSharp.Core.Models;
using VisionSharp.Filters;

namespace VisionSharp.Filters.Tests;

public class FilterTests
{
    private static VsImage CreateTestImage(int w = 100, int h = 100, byte fill = 128)
    {
        var data = new byte[w * h];
        Array.Fill(data, fill);
        return new VsImage(w, h, 1, data);
    }

    private static VsImage CreateNoisyImage(int w = 100, int h = 100)
    {
        var rng = new Random(42);
        var data = new byte[w * h];
        for (var i = 0; i < data.Length; i++)
            data[i] = (byte)rng.Next(256);
        return new VsImage(w, h, 1, data);
    }

    // --- GaussianBlur ---

    [Fact]
    public void GaussianBlur_PreservesDimensions()
    {
        var image = CreateTestImage();
        var result = GaussianBlur.Apply(image, 5, 1.0);
        Assert.Equal(100, result.Width);
        Assert.Equal(100, result.Height);
    }

    [Fact]
    public void GaussianBlur_UniformImage_Unchanged()
    {
        var image = CreateTestImage(50, 50, 128);
        var result = GaussianBlur.Apply(image, 5, 1.0);
        // Allow rounding tolerance of 1 due to floating-point → byte conversion
        for (var i = 5 * 50; i < result.Data.Length - 5 * 50; i++)
            Assert.InRange(result.Data[i], (byte)127, (byte)129);
    }

    [Fact]
    public void GaussianBlur_ReducesNoise()
    {
        var noisy = CreateNoisyImage();
        var blurred = GaussianBlur.Apply(noisy, 7, 2.0);

        double noisyVar = 0, blurredVar = 0;
        for (var i = 10; i < 90 * 100; i++)
        {
            noisyVar += Math.Pow(noisy.Data[i] - 128, 2);
            blurredVar += Math.Pow(blurred.Data[i] - 128, 2);
        }
        Assert.True(blurredVar < noisyVar, "Blur should reduce variance");
    }

    // --- MedianFilter ---

    [Fact]
    public void MedianFilter_PreservesDimensions()
    {
        var image = CreateTestImage();
        var result = MedianFilter.Apply(image, 3);
        Assert.Equal(100, result.Width);
        Assert.Equal(100, result.Height);
    }

    [Fact]
    public void MedianFilter_RemovesSaltPepper()
    {
        var data = new byte[100 * 100];
        Array.Fill(data, (byte)128);
        data[50 * 100 + 50] = 255; // salt
        data[50 * 100 + 60] = 0;   // pepper
        var image = new VsImage(100, 100, 1, data);

        var result = MedianFilter.Apply(image, 3);
        Assert.Equal(128, result.Data[50 * 100 + 50]); // salt removed
        Assert.Equal(128, result.Data[50 * 100 + 60]); // pepper removed
    }

    // --- Morphology ---

    [Fact]
    public void Erode_ShrinksBrightRegion()
    {
        var data = new byte[50 * 50];
        for (var y = 10; y < 40; y++)
            for (var x = 10; x < 40; x++)
                data[y * 50 + x] = 255;
        var image = new VsImage(50, 50, 1, data);

        var result = Morphology.Erode(image, 3);

        Assert.Equal(0, result.Data[10 * 50 + 10]); // corner eroded
        Assert.Equal(255, result.Data[25 * 50 + 25]); // center preserved
    }

    [Fact]
    public void Dilate_ExpandsBrightRegion()
    {
        var data = new byte[50 * 50];
        data[25 * 50 + 25] = 255;
        var image = new VsImage(50, 50, 1, data);

        var result = Morphology.Dilate(image, 3);

        Assert.Equal(255, result.Data[24 * 50 + 25]); // expanded
        Assert.Equal(255, result.Data[25 * 50 + 24]);
        Assert.Equal(255, result.Data[26 * 50 + 25]);
    }

    [Fact]
    public void OpenClose_PreserveDimensions()
    {
        var image = CreateTestImage(50, 50);
        var opened = Morphology.Open(image, 3);
        var closed = Morphology.Close(image, 3);
        Assert.Equal(50, opened.Width);
        Assert.Equal(50, closed.Width);
    }

    // --- ImageFilters ---

    [Fact]
    public void Sharpen_IncreasesContrast()
    {
        var data = new byte[50 * 50];
        for (var y = 0; y < 50; y++)
            for (var x = 0; x < 50; x++)
                data[y * 50 + x] = x < 25 ? (byte)100 : (byte)200;
        var image = new VsImage(50, 50, 1, data);

        var result = ImageFilters.Sharpen(image, 1.0);
        // Edge should be sharper (more extreme values near boundary)
        Assert.NotEqual(image.Data[25 * 50 + 24], result.Data[25 * 50 + 24]);
    }

    [Fact]
    public void Invert_CorrectValues()
    {
        var data = new byte[] { 0, 128, 255 };
        var image = new VsImage(3, 1, 1, data);
        var result = ImageFilters.Invert(image);
        Assert.Equal(255, result.Data[0]);
        Assert.Equal(127, result.Data[1]);
        Assert.Equal(0, result.Data[2]);
    }

    [Fact]
    public void EqualizeHistogram_ExpandsRange()
    {
        // Create low-contrast image (values 100-110)
        var data = new byte[100 * 100];
        var rng = new Random(42);
        for (var i = 0; i < data.Length; i++)
            data[i] = (byte)(100 + rng.Next(11));
        var image = new VsImage(100, 100, 1, data);

        var result = ImageFilters.EqualizeHistogram(image);
        var min = result.Data.Min();
        var max = result.Data.Max();
        Assert.True(max - min > 100, $"Range should expand: min={min}, max={max}");
    }

    [Fact]
    public void BrightnessContrast_Adjusts()
    {
        var image = CreateTestImage(10, 10, 100);
        var result = ImageFilters.AdjustBrightnessContrast(image, alpha: 1.5, beta: 20);
        // 100 * 1.5 + 20 = 170
        Assert.Equal(170, result.Data[0]);
    }
}
