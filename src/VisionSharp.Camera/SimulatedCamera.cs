using System.Collections.Concurrent;
using VisionSharp.Core.Models;

namespace VisionSharp.Camera;

/// <summary>
/// Simulated camera for testing and development.
/// Can replay a sequence of pre-loaded images or generate test patterns.
/// </summary>
public sealed class SimulatedCamera : ICamera
{
    private readonly ConcurrentQueue<VsImage> _imageQueue = new();
    private readonly SemaphoreSlim _frameSemaphore = new(0);
    private bool _connected;
    private bool _grabbing;
    private long _frameCounter;
    private readonly ConcurrentDictionary<string, object> _parameters = new();

    public string Name { get; set; } = "SimulatedCamera";
    public string SerialNumber { get; set; } = "SIM-001";
    public bool IsConnected => _connected;
    public bool IsGrabbing => _grabbing;
    public int Width { get; set; } = 640;
    public int Height { get; set; } = 480;
    public TimeSpan FrameInterval { get; set; } = TimeSpan.FromMilliseconds(33); // ~30fps

    public event EventHandler<FrameEventArgs>? FrameReceived;

    /// <summary>Enqueue an image to be returned by the next GrabAsync call.</summary>
    public void EnqueueImage(VsImage image) => _imageQueue.Enqueue(image);

    /// <summary>Enqueue multiple images for sequential replay.</summary>
    public void EnqueueImages(IEnumerable<VsImage> images)
    {
        foreach (var img in images) _imageQueue.Enqueue(img);
    }

    public Task ConnectAsync(CancellationToken ct = default)
    {
        _connected = true;
        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken ct = default)
    {
        _grabbing = false;
        _connected = false;
        return Task.CompletedTask;
    }

    public Task StartGrabAsync(CancellationToken ct = default)
    {
        EnsureConnected();
        _grabbing = true;
        return Task.CompletedTask;
    }

    public Task StopGrabAsync(CancellationToken ct = default)
    {
        _grabbing = false;
        return Task.CompletedTask;
    }

    public async Task<VsImage?> GrabAsync(TimeSpan? timeout = null, CancellationToken ct = default)
    {
        EnsureConnected();
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(5);

        // If there are queued images, return one
        if (_imageQueue.TryDequeue(out var queued))
        {
            var fid = Interlocked.Increment(ref _frameCounter);
            var args = new FrameEventArgs(queued, fid, DateTime.UtcNow);
            FrameReceived?.Invoke(this, args);
            return queued;
        }

        // Generate a test pattern
        await Task.Delay(FrameInterval, ct);
        var image = GenerateTestPattern();
        var frameId = Interlocked.Increment(ref _frameCounter);
        FrameReceived?.Invoke(this, new FrameEventArgs(image, frameId, DateTime.UtcNow));
        return image;
    }

    public Task TriggerAsync(CancellationToken ct = default)
    {
        _frameSemaphore.Release();
        return Task.CompletedTask;
    }

    public Task<T> GetParameterAsync<T>(string name, CancellationToken ct = default)
    {
        if (_parameters.TryGetValue(name, out var val) && val is T typed)
            return Task.FromResult(typed);
        return Task.FromResult(default(T)!);
    }

    public Task SetParameterAsync<T>(string name, T value, CancellationToken ct = default)
    {
        _parameters[name] = value!;
        return Task.CompletedTask;
    }

    private VsImage GenerateTestPattern()
    {
        var data = new byte[Width * Height];
        var frameNum = (int)_frameCounter;

        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                // Gradient with moving stripe pattern
                var val = (byte)((x + y + frameNum * 5) % 256);
                data[y * Width + x] = val;
            }
        }

        return new VsImage(Width, Height, 1, data);
    }

    private void EnsureConnected()
    {
        if (!_connected) throw new InvalidOperationException("Camera not connected.");
    }

    public void Dispose()
    {
        _grabbing = false;
        _connected = false;
        _frameSemaphore.Dispose();
    }
}
