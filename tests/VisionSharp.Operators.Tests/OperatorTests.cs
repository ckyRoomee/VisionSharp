using VisionSharp.Core.Models;
using VisionSharp.Core.Pipeline;
using VisionSharp.Operators;

namespace VisionSharp.Operators.Tests;

public class OperatorTests
{
    private static VsImage CreateGrayscaleImage(int w, int h, byte fillValue = 0)
    {
        var data = new byte[w * h];
        Array.Fill(data, fillValue);
        return new VsImage(w, h, 1, data);
    }

    private static VsImage CreateImageWithRect(int w, int h, int rx, int ry, int rw, int rh, byte fg = 255)
    {
        var data = new byte[w * h];
        for (var y = ry; y < ry + rh && y < h; y++)
            for (var x = rx; x < rx + rw && x < w; x++)
                data[y * w + x] = fg;
        return new VsImage(w, h, 1, data);
    }

    // --- ThresholdOperator ---

    [Fact]
    public void Threshold_BinarizesImage()
    {
        var data = new byte[4] { 50, 150, 200, 100 };
        var image = new VsImage(2, 2, 1, data);
        var op = new ThresholdOperator { ThresholdValue = 128 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.True(result.IsPass);
        var thresholded = ctx.Get<VsImage>("thresholded_image")!;
        Assert.Equal(0, thresholded.Data[0]);
        Assert.Equal(255, thresholded.Data[1]);
        Assert.Equal(255, thresholded.Data[2]);
        Assert.Equal(0, thresholded.Data[3]);
    }

    [Fact]
    public void Threshold_InvertMode()
    {
        var data = new byte[4] { 50, 150, 200, 100 };
        var image = new VsImage(2, 2, 1, data);
        var op = new ThresholdOperator { ThresholdValue = 128, Invert = true };
        var ctx = new PipelineContext();

        op.Execute(image, ctx);

        var thresholded = ctx.Get<VsImage>("thresholded_image")!;
        Assert.Equal(255, thresholded.Data[0]); // 50 < 128 → 255 (inverted)
        Assert.Equal(0, thresholded.Data[1]);   // 150 >= 128 → 0 (inverted)
    }

    // --- BlobDetectorOperator ---

    [Fact]
    public void BlobDetector_FindsBlobs()
    {
        var image = CreateImageWithRect(100, 100, 10, 10, 20, 20);
        var op = new BlobDetectorOperator { MinArea = 5, MaxDefectCount = 0 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.False(result.IsPass); // 1 blob > MaxDefectCount(0)
        Assert.Single(result.Regions);
        var blob = result.Regions[0];
        Assert.Equal(10, blob.X);
        Assert.Equal(10, blob.Y);
        Assert.Equal(20, blob.Width);
        Assert.Equal(20, blob.Height);
    }

    [Fact]
    public void BlobDetector_FiltersSmallBlobs()
    {
        // Create image with a 2x2 blob (area=4)
        var image = CreateImageWithRect(100, 100, 10, 10, 2, 2);
        var op = new BlobDetectorOperator { MinArea = 10 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.True(result.IsPass);
        Assert.Empty(result.Regions);
    }

    // --- EdgeDetectorOperator ---

    [Fact]
    public void EdgeDetector_DetectsEdges()
    {
        // Create image with sharp vertical edge
        var data = new byte[100 * 100];
        for (var y = 0; y < 100; y++)
            for (var x = 50; x < 100; x++)
                data[y * 100 + x] = 255;
        var image = new VsImage(100, 100, 1, data);

        var op = new EdgeDetectorOperator { EdgeThreshold = 50, MinEdgePixels = 1 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.True(result.IsPass);
        var edgeCount = ctx.GetValue<int>("edge_count");
        Assert.True(edgeCount > 0);
    }

    // --- BrightnessCheckOperator ---

    [Fact]
    public void BrightnessCheck_PassInRange()
    {
        var image = CreateGrayscaleImage(10, 10, 128);
        var op = new BrightnessCheckOperator { MinBrightness = 100, MaxBrightness = 200 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.True(result.IsPass);
    }

    [Fact]
    public void BrightnessCheck_FailTooLow()
    {
        var image = CreateGrayscaleImage(10, 10, 10);
        var op = new BrightnessCheckOperator { MinBrightness = 100, MaxBrightness = 200 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.False(result.IsPass);
    }

    // --- MeasurementOperator ---

    [Fact]
    public void Measurement_MeasuresBoundingBox()
    {
        var image = CreateImageWithRect(100, 100, 20, 30, 40, 25);
        var op = new MeasurementOperator { PixelSize = 0.1 }; // 0.1 mm/pixel
        var ctx = new PipelineContext();
        ctx.Set("thresholded_image", image);

        var result = op.Execute(image, ctx);

        Assert.True(result.IsPass);
        var width = ctx.GetValue<double>("measurement_width");
        var height = ctx.GetValue<double>("measurement_height");
        Assert.Equal(4.0, width, 1); // 40 * 0.1
        Assert.Equal(2.5, height, 1); // 25 * 0.1
    }

    [Fact]
    public void Measurement_FailsWhenOutOfSpec()
    {
        var image = CreateImageWithRect(100, 100, 10, 10, 50, 50);
        var op = new MeasurementOperator { MaxWidth = 30 };
        var ctx = new PipelineContext();
        ctx.Set("thresholded_image", image);

        var result = op.Execute(image, ctx);

        Assert.False(result.IsPass);
    }

    // --- TemplateMatchOperator ---

    [Fact]
    public void TemplateMatch_FindsExactMatch()
    {
        // Create a 50x50 image with gradient background and a distinct 10x10 pattern at (20,20)
        var data = new byte[50 * 50];
        var rng = new Random(42);
        for (var i = 0; i < data.Length; i++) data[i] = (byte)rng.Next(30, 70);
        // Place a distinct pattern at (20,20)
        for (var y = 20; y < 30; y++)
            for (var x = 20; x < 30; x++)
                data[y * 50 + x] = (byte)(180 + (x - 20) * 5 + (y - 20) * 3);

        var image = new VsImage(50, 50, 1, data);

        // Extract template from the image at the known location
        var template = image.Crop(20, 20, 10, 10);

        var op = new TemplateMatchOperator { Template = template, ScoreThreshold = 0.9 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.True(result.IsPass);
        Assert.Single(result.Regions);
        var match = result.Regions[0];
        Assert.Equal(20, match.X);
        Assert.Equal(20, match.Y);
    }

    [Fact]
    public void TemplateMatch_NoTemplate_Fails()
    {
        var image = CreateGrayscaleImage(50, 50, 128);
        var op = new TemplateMatchOperator();
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.False(result.IsPass);
    }

    // --- HistogramOperator ---

    [Fact]
    public void Histogram_ComputesCorrectMean()
    {
        var image = CreateGrayscaleImage(10, 10, 100);
        var op = new HistogramOperator();
        var ctx = new PipelineContext();

        op.Execute(image, ctx);

        var mean = ctx.GetValue<double>("histogram_mean");
        Assert.Equal(100.0, mean, 1);
    }

    [Fact]
    public void Histogram_LowContrast_Fails()
    {
        var image = CreateGrayscaleImage(10, 10, 128); // uniform = stddev 0
        var op = new HistogramOperator { MinStdDev = 10 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.False(result.IsPass);
    }

    [Fact]
    public void Histogram_Saturation_Fails()
    {
        var image = CreateGrayscaleImage(10, 10, 255); // all saturated
        var op = new HistogramOperator { MaxSaturationPercent = 50 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.False(result.IsPass);
    }

    // --- ContourDetectorOperator ---

    [Fact]
    public void ContourDetector_FindsContour()
    {
        var image = CreateImageWithRect(100, 100, 20, 20, 30, 30);
        var op = new ContourDetectorOperator { MinPerimeter = 5 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.True(result.Regions.Count > 0);
        var contourCount = ctx.GetValue<int>("contour_count");
        Assert.True(contourCount > 0);
    }

    [Fact]
    public void ContourDetector_RespectsMaxCount()
    {
        // Create image with two separate rectangles
        var data = new byte[100 * 100];
        for (var y = 10; y < 20; y++)
            for (var x = 10; x < 20; x++)
                data[y * 100 + x] = 255;
        for (var y = 50; y < 60; y++)
            for (var x = 50; x < 60; x++)
                data[y * 100 + x] = 255;
        var image = new VsImage(100, 100, 1, data);

        var op = new ContourDetectorOperator { MinPerimeter = 5, MaxContourCount = 1 };
        var ctx = new PipelineContext();

        var result = op.Execute(image, ctx);

        Assert.False(result.IsPass); // 2 contours > MaxContourCount(1)
    }
}
