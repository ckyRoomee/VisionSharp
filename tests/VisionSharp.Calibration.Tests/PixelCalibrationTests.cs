using VisionSharp.Calibration;
using VisionSharp.Core.Models;

namespace VisionSharp.Calibration.Tests;

public class PixelCalibrationTests
{
    [Fact]
    public void UniformCalibration_CorrectScaling()
    {
        var cal = new PixelCalibration();
        cal.CalibrateUniform(0.05); // 0.05 mm/pixel

        var (wx, wy) = cal.PixelToWorld(200, 400);
        Assert.Equal(10.0, wx, 5);
        Assert.Equal(20.0, wy, 5);
    }

    [Fact]
    public void UniformCalibration_RoundTrip()
    {
        var cal = new PixelCalibration();
        cal.CalibrateUniform(0.1);

        var (wx, wy) = cal.PixelToWorld(150, 250);
        var (px, py) = cal.WorldToPixel(wx, wy);

        Assert.Equal(150, px, 3);
        Assert.Equal(250, py, 3);
    }

    [Fact]
    public void TwoPointCalibration_PureScale()
    {
        var cal = new PixelCalibration();
        cal.CalibrateFromTwoPoints(
            (0, 0), (0, 0),
            (100, 0), (10, 0));

        var (wx, wy) = cal.PixelToWorld(200, 0);
        Assert.Equal(20.0, wx, 3);
        Assert.Equal(0.0, wy, 3);
    }

    [Fact]
    public void TwoPointCalibration_WithRotation()
    {
        var cal = new PixelCalibration();
        // 90 degree rotation: pixel right → world up
        cal.CalibrateFromTwoPoints(
            (0, 0), (0, 0),
            (100, 0), (0, 10));

        var (wx, wy) = cal.PixelToWorld(100, 0);
        Assert.Equal(0.0, wx, 3);
        Assert.Equal(10.0, wy, 3);
    }

    [Fact]
    public void MultiPointCalibration_LinearFit()
    {
        var cal = new PixelCalibration();
        var pixelPts = new (double, double)[] { (0, 0), (100, 0), (0, 100), (100, 100) };
        var worldPts = new (double, double)[] { (0, 0), (10, 0), (0, 10), (10, 10) };

        cal.CalibrateFromPoints(pixelPts, worldPts);

        var (wx, wy) = cal.PixelToWorld(50, 50);
        Assert.Equal(5.0, wx, 3);
        Assert.Equal(5.0, wy, 3);
    }

    [Fact]
    public void MultiPointCalibration_RmsError()
    {
        var cal = new PixelCalibration();
        var pixelPts = new (double, double)[] { (0, 0), (100, 0), (0, 100), (100, 100) };
        var worldPts = new (double, double)[] { (0, 0), (10, 0), (0, 10), (10, 10) };

        cal.CalibrateFromPoints(pixelPts, worldPts);
        var rms = cal.ComputeRmsError(pixelPts, worldPts);

        Assert.True(rms < 0.01, $"RMS error too high: {rms}");
    }

    [Fact]
    public void MeasureRegion_CorrectDimensions()
    {
        var cal = new PixelCalibration();
        cal.CalibrateUniform(0.1);

        var region = new Region(100, 200, 50, 30);
        var (w, h) = cal.MeasureRegion(region);

        Assert.Equal(5.0, w, 3);
        Assert.Equal(3.0, h, 3);
    }

    [Fact]
    public void NotCalibrated_Throws()
    {
        var cal = new PixelCalibration();
        Assert.Throws<InvalidOperationException>(() => cal.PixelToWorld(0, 0));
    }

    [Fact]
    public void TooFewPoints_Throws()
    {
        var cal = new PixelCalibration();
        var pts = new (double, double)[] { (0, 0), (1, 1) };
        Assert.Throws<ArgumentException>(() => cal.CalibrateFromPoints(pts, pts));
    }
}
