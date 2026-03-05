using VisionSharp.Calibration;
using VisionSharp.Core.Models;

namespace VisionSharp.Calibration.Tests;

public class DistortionCorrectionTests
{
    [Fact]
    public void NoDistortion_ImageUnchanged()
    {
        var dc = new DistortionCorrection();
        dc.SetIntrinsics(500, 500, 50, 50);
        dc.SetDistortion(0, 0, 0, 0); // no distortion

        // Create a 100x100 image with a known pattern
        var data = new byte[100 * 100];
        for (var i = 0; i < data.Length; i++) data[i] = (byte)(i % 256);
        var image = new VsImage(100, 100, 1, data);

        var result = dc.Undistort(image);

        // Most pixels should be identical (edges may differ due to interpolation bounds)
        var matchCount = 0;
        for (var y = 5; y < 95; y++)
            for (var x = 5; x < 95; x++)
                if (result.Data[y * 100 + x] == image.Data[y * 100 + x])
                    matchCount++;

        Assert.True(matchCount > 7000, $"Only {matchCount} pixels matched");
    }

    [Fact]
    public void UndistortPoint_NoDistortion_SamePoint()
    {
        var dc = new DistortionCorrection();
        dc.SetIntrinsics(1000, 1000, 320, 240);
        dc.SetDistortion(0, 0, 0, 0);

        var (x, y) = dc.UndistortPoint(100, 200);

        Assert.Equal(100, x, 1);
        Assert.Equal(200, y, 1);
    }

    [Fact]
    public void Undistort_OutputSameDimensions()
    {
        var dc = new DistortionCorrection();
        dc.SetIntrinsics(500, 500, 160, 120);
        dc.SetDistortion(-0.1, 0.01, 0, 0);

        var image = new VsImage(320, 240, 1, new byte[320 * 240]);
        var result = dc.Undistort(image);

        Assert.Equal(320, result.Width);
        Assert.Equal(240, result.Height);
    }
}
