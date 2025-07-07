// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.SmartRetry;

/// <summary>
/// Captures the state of a single retry execution, passed to callbacks and
/// <see cref="RetryOptions.OnRetry"/> after each failed attempt.
/// </summary>
public sealed class RetryContext
{
    internal RetryContext(
        string operationKey,
        int attempt,
        int maxAttempts,
        Exception lastException,
        TimeSpan nextDelay,
        DateTimeOffset startedAt)
    {
        OperationKey = operationKey;
        Attempt = attempt;
        MaxAttempts = maxAttempts;
        LastException = lastException;
        NextDelay = nextDelay;
        StartedAt = startedAt;
        ElapsedTime = DateTimeOffset.UtcNow - startedAt;
    }

    /// <summary>Logical name of the retried operation (set via the builder).</summary>
    public string OperationKey { get; }

    /// <summary>Current attempt number (1-based).</summary>
    public int Attempt { get; }

    /// <summary>Maximum number of attempts configured in the policy.</summary>
    public int MaxAttempts { get; }

    /// <summary>Exception thrown by the most recent attempt.</summary>
    public Exception LastException { get; }

    /// <summary>Delay the policy will wait before the next attempt.</summary>
    public TimeSpan NextDelay { get; }

    /// <summary>UTC timestamp when the first attempt was made.</summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>Wall-clock time elapsed since the first attempt.</summary>
    public TimeSpan ElapsedTime { get; }

    /// <summary>True when this is the final permitted retry (attempt == maxAttempts - 1).</summary>
    public bool IsLastRetry => Attempt >= MaxAttempts - 1;

    /// <summary>Arbitrary metadata that callers may attach for cross-callback correlation.</summary>
    public IDictionary<string, object?> Properties { get; } = new Dictionary<string, object?>();

    /// <inheritdoc />
    public override string ToString() =>
        $"[{OperationKey}] Attempt {Attempt}/{MaxAttempts} failed after {ElapsedTime.TotalMilliseconds:0}ms. " +
        $"Next delay: {NextDelay.TotalMilliseconds:0}ms. Exception: {LastException.GetType().Name}";
}
