using VisionSharp.Core.Models;

namespace VisionSharp.Camera;

/// <summary>
/// Unified camera interface for industrial camera integration.
/// Abstracts GigE Vision, USB3 Vision, and other camera types.
/// </summary>
public interface ICamera : IDisposable
{
    string Name { get; }
    string SerialNumber { get; }
    bool IsConnected { get; }
    bool IsGrabbing { get; }
    int Width { get; }
    int Height { get; }

    Task ConnectAsync(CancellationToken ct = default);
    Task DisconnectAsync(CancellationToken ct = default);
    Task StartGrabAsync(CancellationToken ct = default);
    Task StopGrabAsync(CancellationToken ct = default);

    /// <summary>Grabs a single frame with optional timeout.</summary>
    Task<VsImage?> GrabAsync(TimeSpan? timeout = null, CancellationToken ct = default);

    /// <summary>Triggers a software trigger (for trigger mode cameras).</summary>
    Task TriggerAsync(CancellationToken ct = default);

    /// <summary>Gets a camera parameter value.</summary>
    Task<T> GetParameterAsync<T>(string name, CancellationToken ct = default);

    /// <summary>Sets a camera parameter value.</summary>
    Task SetParameterAsync<T>(string name, T value, CancellationToken ct = default);

    /// <summary>Event raised when a new frame is received.</summary>
    event EventHandler<FrameEventArgs>? FrameReceived;
}

public sealed class FrameEventArgs(VsImage image, long frameId, DateTime timestamp) : EventArgs
{
    public VsImage Image => image;
    public long FrameId => frameId;
    public DateTime Timestamp => timestamp;
}
