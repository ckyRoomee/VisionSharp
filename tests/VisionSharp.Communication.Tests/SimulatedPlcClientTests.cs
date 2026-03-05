using VisionSharp.Communication;

namespace VisionSharp.Communication.Tests;

public class SimulatedPlcClientTests
{
    [Fact]
    public async Task Bool_WriteRead_RoundTrip()
    {
        using var plc = new SimulatedPlcClient();
        await plc.ConnectAsync();

        await plc.WriteBoolAsync("C0", true);
        Assert.True(await plc.ReadBoolAsync("C0"));

        await plc.WriteBoolAsync("C0", false);
        Assert.False(await plc.ReadBoolAsync("C0"));
    }

    [Fact]
    public async Task Int16_WriteRead_RoundTrip()
    {
        using var plc = new SimulatedPlcClient();
        await plc.ConnectAsync();

        await plc.WriteInt16Async("HR0", 12345);
        Assert.Equal(12345, await plc.ReadInt16Async("HR0"));

        await plc.WriteInt16Async("HR1", -100);
        Assert.Equal(-100, await plc.ReadInt16Async("HR1"));
    }

    [Fact]
    public async Task Int32_WriteRead_RoundTrip()
    {
        using var plc = new SimulatedPlcClient();
        await plc.ConnectAsync();

        await plc.WriteInt32Async("HR10", 1_000_000);
        Assert.Equal(1_000_000, await plc.ReadInt32Async("HR10"));
    }

    [Fact]
    public async Task Float_WriteRead_RoundTrip()
    {
        using var plc = new SimulatedPlcClient();
        await plc.ConnectAsync();

        await plc.WriteFloatAsync("HR20", 3.14f);
        Assert.Equal(3.14f, await plc.ReadFloatAsync("HR20"));
    }

    [Fact]
    public async Task Bytes_WriteRead_RoundTrip()
    {
        using var plc = new SimulatedPlcClient();
        await plc.ConnectAsync();

        var data = new byte[] { 1, 2, 3, 4, 5 };
        await plc.WriteBytesAsync("HR30", data);
        var result = await plc.ReadBytesAsync("HR30", 5);
        Assert.Equal(data, result);
    }

    [Fact]
    public async Task NotConnected_Throws()
    {
        using var plc = new SimulatedPlcClient();
        await Assert.ThrowsAsync<InvalidOperationException>(() => plc.ReadBoolAsync("C0"));
    }

    [Fact]
    public async Task ReadUnset_ReturnsDefault()
    {
        using var plc = new SimulatedPlcClient();
        await plc.ConnectAsync();

        Assert.False(await plc.ReadBoolAsync("C99"));
        Assert.Equal(0, await plc.ReadInt16Async("HR99"));
        Assert.Equal(0f, await plc.ReadFloatAsync("HR99"));
    }

    [Fact]
    public async Task ConnectDisconnect_StateTracked()
    {
        using var plc = new SimulatedPlcClient();
        Assert.False(plc.IsConnected);

        await plc.ConnectAsync();
        Assert.True(plc.IsConnected);

        await plc.DisconnectAsync();
        Assert.False(plc.IsConnected);
    }
}
