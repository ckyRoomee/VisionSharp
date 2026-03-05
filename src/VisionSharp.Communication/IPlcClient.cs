namespace VisionSharp.Communication;

/// <summary>
/// Unified interface for PLC communication. Supports reading and writing
/// various data types at specified addresses.
/// </summary>
public interface IPlcClient : IDisposable
{
    string Name { get; }
    bool IsConnected { get; }

    Task ConnectAsync(CancellationToken ct = default);
    Task DisconnectAsync(CancellationToken ct = default);

    Task<bool> ReadBoolAsync(string address, CancellationToken ct = default);
    Task<short> ReadInt16Async(string address, CancellationToken ct = default);
    Task<int> ReadInt32Async(string address, CancellationToken ct = default);
    Task<float> ReadFloatAsync(string address, CancellationToken ct = default);
    Task<byte[]> ReadBytesAsync(string address, int length, CancellationToken ct = default);

    Task WriteBoolAsync(string address, bool value, CancellationToken ct = default);
    Task WriteInt16Async(string address, short value, CancellationToken ct = default);
    Task WriteInt32Async(string address, int value, CancellationToken ct = default);
    Task WriteFloatAsync(string address, float value, CancellationToken ct = default);
    Task WriteBytesAsync(string address, byte[] data, CancellationToken ct = default);
}
