using VisionSharp.Core.Models;

namespace VisionSharp.Core.Pipeline;

/// <summary>
/// Shared context that flows through the pipeline, allowing operators to exchange data.
/// </summary>
public sealed class PipelineContext
{
    private readonly Dictionary<string, object> _store = new();

    public IReadOnlyList<InspectionResult> Results => _results.AsReadOnly();
    private readonly List<InspectionResult> _results = [];

    public void Set<T>(string key, T value) where T : notnull => _store[key] = value;

    public T? Get<T>(string key) where T : class =>
        _store.TryGetValue(key, out var value) ? value as T : null;

    public T GetValue<T>(string key, T defaultValue = default!) where T : struct =>
        _store.TryGetValue(key, out var value) && value is T typed ? typed : defaultValue;

    public bool Has(string key) => _store.ContainsKey(key);

    internal void AddResult(InspectionResult result) => _results.Add(result);
}
