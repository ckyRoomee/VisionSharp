using VisionSharp.Barcode;
using VisionSharp.Core.Models;

namespace VisionSharp.Barcode.Tests;

public class BarcodeTests
{
    [Fact]
    public void Decoder_CanBeCreated()
    {
        var decoder = new Code128Decoder();
        Assert.NotNull(decoder);
    }

    [Fact]
    public void Decoder_EmptyImage_ReturnsEmpty()
    {
        var decoder = new Code128Decoder();
        var image = new VsImage(100, 50, 1, new byte[5000]);
        var results = decoder.Decode(image);
        Assert.Empty(results);
    }

    [Fact]
    public void Decoder_UniformImage_ReturnsEmpty()
    {
        var decoder = new Code128Decoder();
        var data = new byte[200 * 50];
        Array.Fill(data, (byte)128);
        var image = new VsImage(200, 50, 1, data);
        var results = decoder.Decode(image);
        Assert.Empty(results);
    }

    [Fact]
    public void BarcodeResult_HasCorrectProperties()
    {
        var result = new BarcodeResult("Code128", "TEST123");
        Assert.Equal("Code128", result.Format);
        Assert.Equal("TEST123", result.Data);
    }
}
