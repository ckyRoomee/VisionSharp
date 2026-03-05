using System.Buffers.Binary;
using System.Net.Sockets;

namespace VisionSharp.Communication;

/// <summary>
/// Modbus TCP client implementing the IPlcClient interface.
/// Address format: "40001" (holding registers), "00001" (coils), "10001" (discrete inputs), "30001" (input registers).
/// </summary>
public sealed class ModbusTcpClient : IPlcClient
{
    private readonly string _host;
    private readonly int _port;
    private readonly byte _unitId;
    private TcpClient? _tcp;
    private NetworkStream? _stream;
    private ushort _transactionId;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public string Name => $"ModbusTCP({_host}:{_port})";
    public bool IsConnected => _tcp?.Connected ?? false;
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(3);

    public ModbusTcpClient(string host, int port = 502, byte unitId = 1)
    {
        _host = host;
        _port = port;
        _unitId = unitId;
    }

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        _tcp = new TcpClient();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Timeout);
        await _tcp.ConnectAsync(_host, _port, cts.Token);
        _stream = _tcp.GetStream();
        _stream.ReadTimeout = (int)Timeout.TotalMilliseconds;
        _stream.WriteTimeout = (int)Timeout.TotalMilliseconds;
    }

    public Task DisconnectAsync(CancellationToken ct = default)
    {
        _stream?.Dispose();
        _tcp?.Dispose();
        _stream = null;
        _tcp = null;
        return Task.CompletedTask;
    }

    // --- Read Operations ---

    public async Task<bool> ReadBoolAsync(string address, CancellationToken ct = default)
    {
        var (area, offset) = ParseAddress(address);
        var fc = area switch
        {
            AddressArea.Coil => (byte)0x01,
            AddressArea.DiscreteInput => (byte)0x02,
            _ => throw new ArgumentException($"Cannot read bool from {area} area")
        };

        var response = await SendRequestAsync(fc, offset, 1, ct);
        return (response[0] & 0x01) != 0;
    }

    public async Task<short> ReadInt16Async(string address, CancellationToken ct = default)
    {
        var data = await ReadRegistersAsync(address, 1, ct);
        return BinaryPrimitives.ReadInt16BigEndian(data);
    }

    public async Task<int> ReadInt32Async(string address, CancellationToken ct = default)
    {
        var data = await ReadRegistersAsync(address, 2, ct);
        return BinaryPrimitives.ReadInt32BigEndian(data);
    }

    public async Task<float> ReadFloatAsync(string address, CancellationToken ct = default)
    {
        var data = await ReadRegistersAsync(address, 2, ct);
        var intVal = BinaryPrimitives.ReadInt32BigEndian(data);
        return BitConverter.Int32BitsToSingle(intVal);
    }

    public async Task<byte[]> ReadBytesAsync(string address, int length, CancellationToken ct = default)
    {
        var registerCount = (ushort)((length + 1) / 2);
        var data = await ReadRegistersAsync(address, registerCount, ct);
        return data[..length];
    }

    // --- Write Operations ---

    public async Task WriteBoolAsync(string address, bool value, CancellationToken ct = default)
    {
        var (area, offset) = ParseAddress(address);
        if (area != AddressArea.Coil)
            throw new ArgumentException("Can only write bool to coil addresses (0xxxx).");

        var payload = new byte[4];
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(0), offset);
        payload[2] = value ? (byte)0xFF : (byte)0x00;
        payload[3] = 0x00;

        await SendRawRequestAsync(0x05, payload, ct);
    }

    public async Task WriteInt16Async(string address, short value, CancellationToken ct = default)
    {
        var (area, offset) = ParseAddress(address);
        ValidateWritableRegister(area);

        var payload = new byte[4];
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(0), offset);
        BinaryPrimitives.WriteInt16BigEndian(payload.AsSpan(2), value);

        await SendRawRequestAsync(0x06, payload, ct);
    }

    public async Task WriteInt32Async(string address, int value, CancellationToken ct = default)
    {
        var (area, offset) = ParseAddress(address);
        ValidateWritableRegister(area);

        var data = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(data, value);
        await WriteRegistersAsync(offset, data, ct);
    }

    public async Task WriteFloatAsync(string address, float value, CancellationToken ct = default)
    {
        var (area, offset) = ParseAddress(address);
        ValidateWritableRegister(area);

        var intVal = BitConverter.SingleToInt32Bits(value);
        var data = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(data, intVal);
        await WriteRegistersAsync(offset, data, ct);
    }

    public async Task WriteBytesAsync(string address, byte[] data, CancellationToken ct = default)
    {
        var (area, offset) = ParseAddress(address);
        ValidateWritableRegister(area);

        // Pad to even length for register alignment
        var padded = data;
        if (data.Length % 2 != 0)
        {
            padded = new byte[data.Length + 1];
            data.CopyTo(padded, 0);
        }
        await WriteRegistersAsync(offset, padded, ct);
    }

    // --- Internal Protocol ---

    private async Task<byte[]> ReadRegistersAsync(string address, ushort count, CancellationToken ct)
    {
        var (area, offset) = ParseAddress(address);
        var fc = area switch
        {
            AddressArea.HoldingRegister => (byte)0x03,
            AddressArea.InputRegister => (byte)0x04,
            _ => throw new ArgumentException($"Cannot read register from {area} area")
        };

        return await SendRequestAsync(fc, offset, count, ct);
    }

    private async Task<byte[]> SendRequestAsync(byte functionCode, ushort startAddress, ushort quantity, CancellationToken ct)
    {
        var payload = new byte[4];
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(0), startAddress);
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(2), quantity);

        return await SendRawRequestAsync(functionCode, payload, ct);
    }

    private async Task<byte[]> SendRawRequestAsync(byte functionCode, byte[] payload, CancellationToken ct)
    {
        EnsureConnected();

        await _lock.WaitAsync(ct);
        try
        {
            var tid = _transactionId++;

            // MBAP Header (7 bytes) + Unit ID + FC + Payload
            var request = new byte[7 + 1 + 1 + payload.Length];
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(0), tid); // Transaction ID
            // Protocol ID = 0 (bytes 2-3)
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(4), (ushort)(payload.Length + 2)); // Length
            request[6] = _unitId;
            request[7] = functionCode;
            payload.CopyTo(request.AsSpan(8));

            await _stream!.WriteAsync(request, ct);

            // Read MBAP header
            var header = new byte[7];
            await ReadExactAsync(header, ct);

            var responseLength = BinaryPrimitives.ReadUInt16BigEndian(header.AsSpan(4));
            var pdu = new byte[responseLength];
            await ReadExactAsync(pdu, ct);

            // Check for error response
            if ((pdu[1] & 0x80) != 0)
            {
                var errorCode = pdu.Length > 2 ? pdu[2] : (byte)0;
                throw new ModbusException(functionCode, errorCode);
            }

            // Return data portion (skip unit ID, FC, byte count)
            if (pdu.Length > 3)
            {
                var byteCount = pdu[2];
                return pdu[3..(3 + byteCount)];
            }

            return pdu[2..];
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task WriteRegistersAsync(ushort startAddress, byte[] data, CancellationToken ct)
    {
        var registerCount = (ushort)(data.Length / 2);
        var payload = new byte[5 + data.Length];
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(0), startAddress);
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(2), registerCount);
        payload[4] = (byte)data.Length;
        data.CopyTo(payload.AsSpan(5));

        await SendRawRequestAsync(0x10, payload, ct);
    }

    private async Task ReadExactAsync(byte[] buffer, CancellationToken ct)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await _stream!.ReadAsync(buffer.AsMemory(offset), ct);
            if (read == 0) throw new IOException("Connection closed by remote host.");
            offset += read;
        }
    }

    private void EnsureConnected()
    {
        if (!IsConnected || _stream == null)
            throw new InvalidOperationException("Not connected. Call ConnectAsync first.");
    }

    private static void ValidateWritableRegister(AddressArea area)
    {
        if (area != AddressArea.HoldingRegister)
            throw new ArgumentException("Can only write to holding register addresses (4xxxx).");
    }

    private static (AddressArea Area, ushort Offset) ParseAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            throw new ArgumentException("Address cannot be empty.");

        // Support numeric format: 00001=coil, 10001=discrete, 30001=input reg, 40001=holding reg
        if (int.TryParse(address, out var numAddr))
        {
            return numAddr switch
            {
                >= 40001 and <= 49999 => (AddressArea.HoldingRegister, (ushort)(numAddr - 40001)),
                >= 30001 and <= 39999 => (AddressArea.InputRegister, (ushort)(numAddr - 30001)),
                >= 10001 and <= 19999 => (AddressArea.DiscreteInput, (ushort)(numAddr - 10001)),
                >= 1 and <= 9999 => (AddressArea.Coil, (ushort)(numAddr - 1)),
                _ => throw new ArgumentException($"Invalid Modbus address: {address}")
            };
        }

        // Support prefix format: C0, DI0, IR0, HR0
        if (address.StartsWith("HR", StringComparison.OrdinalIgnoreCase))
            return (AddressArea.HoldingRegister, ushort.Parse(address[2..]));
        if (address.StartsWith("IR", StringComparison.OrdinalIgnoreCase))
            return (AddressArea.InputRegister, ushort.Parse(address[2..]));
        if (address.StartsWith("DI", StringComparison.OrdinalIgnoreCase))
            return (AddressArea.DiscreteInput, ushort.Parse(address[2..]));
        if (address.StartsWith("C", StringComparison.OrdinalIgnoreCase))
            return (AddressArea.Coil, ushort.Parse(address[1..]));

        throw new ArgumentException($"Cannot parse address: {address}");
    }

    public void Dispose()
    {
        _stream?.Dispose();
        _tcp?.Dispose();
        _lock.Dispose();
    }

    private enum AddressArea
    {
        Coil,
        DiscreteInput,
        InputRegister,
        HoldingRegister
    }
}

public sealed class ModbusException(byte functionCode, byte errorCode) : Exception(
    $"Modbus error: FC=0x{functionCode:X2}, Error=0x{errorCode:X2} ({GetErrorDescription(errorCode)})")
{
    public byte FunctionCode => functionCode;
    public byte ErrorCode => errorCode;

    private static string GetErrorDescription(byte code) => code switch
    {
        0x01 => "Illegal Function",
        0x02 => "Illegal Data Address",
        0x03 => "Illegal Data Value",
        0x04 => "Server Device Failure",
        _ => "Unknown"
    };
}
