// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Collections.Concurrent;

namespace Zaiets.SmartRetry;

/// <summary>
/// Lightweight, thread-safe in-process metrics collector for retry operations.
/// Attach it to a policy's <see cref="RetryOptions.OnRetry"/> callback to gather
/// real-time statistics without any external dependency.
/// </summary>
public sealed class RetryMetrics
{
    private readonly ConcurrentDictionary<string, OperationMetrics> _metrics = new();

    /// <summary>
    /// Returns the <see cref="Func{RetryContext,Task}"/> to pass to
    /// <see cref="RetryPolicyBuilder.OnRetry(Func{RetryContext, Task})"/>.
    /// </summary>
    public Func<RetryContext, Task> AsRetryCallback() =>
        ctx =>
        {
            var om = _metrics.GetOrAdd(ctx.OperationKey, _ => new OperationMetrics());
            om.Record(ctx);
            return Task.CompletedTask;
        };

    /// <summary>Retrieves a snapshot of metrics for <paramref name="operationKey"/>.</summary>
    public OperationMetricsSnapshot? GetSnapshot(string operationKey) =>
        _metrics.TryGetValue(operationKey, out var om) ? om.Snapshot() : null;

    /// <summary>Returns snapshots for all tracked operations.</summary>
    public IReadOnlyDictionary<string, OperationMetricsSnapshot> GetAllSnapshots() =>
        _metrics.ToDictionary(kv => kv.Key, kv => kv.Value.Snapshot());

    /// <summary>Resets all collected metrics.</summary>
    public void Reset() => _metrics.Clear();
}

/// <summary>Mutable metrics state for a single operation key.</summary>
internal sealed class OperationMetrics
{
    private long _totalRetries;
    private long _totalDelayMs;
    private long _maxDelayMs;
    private long _lastAttempt;
    private readonly object _lock = new();

    internal void Record(RetryContext ctx)
    {
        long delayMs = (long)ctx.NextDelay.TotalMilliseconds;
        lock (_lock)
        {
            _totalRetries++;
            _totalDelayMs += delayMs;
            if (delayMs > _maxDelayMs) _maxDelayMs = delayMs;
            _lastAttempt = ctx.Attempt;
        }
    }

    internal OperationMetricsSnapshot Snapshot()
    {
        lock (_lock)
        {
            return new OperationMetricsSnapshot(
                TotalRetries: _totalRetries,
                TotalDelayMs: _totalDelayMs,
                MaxDelayMs: _maxDelayMs,
                AverageDelayMs: _totalRetries > 0 ? _totalDelayMs / (double)_totalRetries : 0,
                LastAttemptNumber: (int)_lastAttempt);
        }
    }
}

/// <summary>Immutable snapshot of retry metrics for a single operation.</summary>
public sealed record OperationMetricsSnapshot(
    long TotalRetries,
    long TotalDelayMs,
    long MaxDelayMs,
    double AverageDelayMs,
    int LastAttemptNumber);
