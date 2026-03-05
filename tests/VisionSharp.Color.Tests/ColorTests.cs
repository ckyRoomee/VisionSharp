using VisionSharp.Color;
using VisionSharp.Core.Models;

namespace VisionSharp.Color.Tests;

public class ColorTests
{
    [Fact]
    public void BgrToRgb_SwapsChannels()
    {
        var data = new byte[] { 10, 20, 30 }; // B=10, G=20, R=30
        var image = new VsImage(1, 1, 3, data);

        var rgb = ColorSpace.BgrToRgb(image);

        Assert.Equal(30, rgb.Data[0]); // R
        Assert.Equal(20, rgb.Data[1]); // G
        Assert.Equal(10, rgb.Data[2]); // B
    }

    [Fact]
    public void BgrToHsv_Red()
    {
        // Pure red in BGR = (0, 0, 255)
        var data = new byte[] { 0, 0, 255 };
        var image = new VsImage(1, 1, 3, data);

        var hsv = ColorSpace.BgrToHsv(image);

        Assert.Equal(0, hsv.Data[0]);     // H=0 (red)
        Assert.Equal(255, hsv.Data[1]);   // S=255
        Assert.Equal(255, hsv.Data[2]);   // V=255
    }

    [Fact]
    public void BgrToHsv_Green()
    {
        var data = new byte[] { 0, 255, 0 }; // pure green
        var image = new VsImage(1, 1, 3, data);

        var hsv = ColorSpace.BgrToHsv(image);

        Assert.Equal(60, hsv.Data[0]); // H=120/2=60 (green)
        Assert.Equal(255, hsv.Data[1]);
        Assert.Equal(255, hsv.Data[2]);
    }

    [Fact]
    public void HsvToBgr_RoundTrip()
    {
        var data = new byte[] { 100, 150, 200 }; // arbitrary BGR
        var image = new VsImage(1, 1, 3, data);

        var hsv = ColorSpace.BgrToHsv(image);
        var back = ColorSpace.HsvToBgr(hsv);

        // Allow +-2 tolerance due to quantization
        Assert.InRange(back.Data[0], (byte)(data[0] - 2), (byte)(data[0] + 2));
        Assert.InRange(back.Data[1], (byte)(data[1] - 2), (byte)(data[1] + 2));
        Assert.InRange(back.Data[2], (byte)(data[2] - 2), (byte)(data[2] + 2));
    }

    [Fact]
    public void ExtractChannel_Works()
    {
        var data = new byte[] { 10, 20, 30, 40, 50, 60 }; // 2 pixels
        var image = new VsImage(2, 1, 3, data);

        var ch1 = ColorSpace.ExtractChannel(image, 1);

        Assert.Equal(1, ch1.Channels);
        Assert.Equal(20, ch1.Data[0]);
        Assert.Equal(50, ch1.Data[1]);
    }

    [Fact]
    public void InRangeHsv_FiltersCorrectly()
    {
        // Create 3 pixels: red(H=0), green(H=60), blue(H=120)
        var data = new byte[] { 0, 255, 255, 60, 255, 255, 120, 255, 255 };
        var hsv = new VsImage(3, 1, 3, data);

        var mask = ColorSpace.InRangeHsv(hsv, 50, 70, 200, 255, 200, 255);

        Assert.Equal(0, mask.Data[0]);     // red - not in range
        Assert.Equal(255, mask.Data[1]);   // green - in range
        Assert.Equal(0, mask.Data[2]);     // blue - not in range
    }

    [Fact]
    public void ColorMatcher_ClassifiesCorrectly()
    {
        var matcher = new ColorMatcher();
        matcher.AddClass("red", 0, 200, 200, 40);
        matcher.AddClass("green", 60, 200, 200, 40);
        matcher.AddClass("blue", 120, 200, 200, 40);

        Assert.Equal("red", matcher.Classify(5, 220, 230));
        Assert.Equal("green", matcher.Classify(58, 210, 200));
        Assert.Equal("blue", matcher.Classify(118, 230, 210));
        Assert.Equal("unknown", matcher.Classify(90, 100, 100));
    }
}
