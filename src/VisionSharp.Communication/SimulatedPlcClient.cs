using System.Buffers.Binary;
using System.Collections.Concurrent;

namespace VisionSharp.Communication;

/// <summary>
/// In-memory simulated PLC client for testing and development.
/// Stores data in a simple dictionary, no network required.
/// </summary>
public sealed class SimulatedPlcClient : IPlcClient
{
    private readonly ConcurrentDictionary<string, byte[]> _memory = new();
    private bool _connected;

    public string Name => "SimulatedPLC";
    public bool IsConnected => _connected;

    /// <summary>Optional delay to simulate network latency.</summary>
    public TimeSpan SimulatedDelay { get; set; } = TimeSpan.Zero;

    public Task ConnectAsync(CancellationToken ct = default)
    {
        _connected = true;
        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken ct = default)
    {
        _connected = false;
        return Task.CompletedTask;
    }

    public async Task<bool> ReadBoolAsync(string address, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        return _memory.TryGetValue(address, out var data) && data.Length >= 1 && data[0] != 0;
    }

    public async Task<short> ReadInt16Async(string address, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        return _memory.TryGetValue(address, out var data) && data.Length >= 2
            ? BinaryPrimitives.ReadInt16LittleEndian(data)
            : (short)0;
    }

    public async Task<int> ReadInt32Async(string address, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        return _memory.TryGetValue(address, out var data) && data.Length >= 4
            ? BinaryPrimitives.ReadInt32LittleEndian(data)
            : 0;
    }

    public async Task<float> ReadFloatAsync(string address, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        if (!_memory.TryGetValue(address, out var data) || data.Length < 4) return 0f;
        var intVal = BinaryPrimitives.ReadInt32LittleEndian(data);
        return BitConverter.Int32BitsToSingle(intVal);
    }

    public async Task<byte[]> ReadBytesAsync(string address, int length, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        if (!_memory.TryGetValue(address, out var data)) return new byte[length];
        var result = new byte[length];
        Array.Copy(data, result, Math.Min(data.Length, length));
        return result;
    }

    public async Task WriteBoolAsync(string address, bool value, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        _memory[address] = [value ? (byte)1 : (byte)0];
    }

    public async Task WriteInt16Async(string address, short value, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        var data = new byte[2];
        BinaryPrimitives.WriteInt16LittleEndian(data, value);
        _memory[address] = data;
    }

    public async Task WriteInt32Async(string address, int value, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        var data = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(data, value);
        _memory[address] = data;
    }

    public async Task WriteFloatAsync(string address, float value, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        var intVal = BitConverter.SingleToInt32Bits(value);
        var data = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(data, intVal);
        _memory[address] = data;
    }

    public async Task WriteBytesAsync(string address, byte[] data, CancellationToken ct = default)
    {
        await DelayIfNeeded(ct);
        EnsureConnected();
        _memory[address] = (byte[])data.Clone();
    }

    private void EnsureConnected()
    {
        if (!_connected) throw new InvalidOperationException("Not connected.");
    }

    private async Task DelayIfNeeded(CancellationToken ct)
    {
        if (SimulatedDelay > TimeSpan.Zero)
            await Task.Delay(SimulatedDelay, ct);
    }

    public void Dispose() => _connected = false;
}
