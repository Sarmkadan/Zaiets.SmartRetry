// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.SmartRetry;

/// <summary>
/// Thrown when all configured attempts have been exhausted without a successful result.
/// </summary>
public sealed class RetryExhaustedException : Exception
{
    /// <summary>Number of attempts that were made before giving up.</summary>
    public int Attempts { get; }

    /// <summary>Total wall-clock time spent across all attempts and delays.</summary>
    public TimeSpan TotalElapsed { get; }

    /// <inheritdoc cref="RetryExhaustedException"/>
    public RetryExhaustedException(int attempts, TimeSpan totalElapsed, Exception innerException)
        : base(
            $"Operation failed after {attempts} attempt(s) over {totalElapsed.TotalSeconds:0.##}s. " +
            $"See inner exception for the last error.",
            innerException)
    {
        Attempts = attempts;
        TotalElapsed = totalElapsed;
    }
}

/// <summary>
/// Thrown when an operation is attempted while the circuit breaker is in the
/// <see cref="CircuitState.Open"/> state.
/// </summary>
public sealed class CircuitBreakerOpenException : Exception
{
    /// <summary>Logical name of the circuit that is open.</summary>
    public string CircuitName { get; }

    /// <summary>UTC time after which the circuit will allow a probe request.</summary>
    public DateTimeOffset RecoveryAt { get; }

    /// <inheritdoc cref="CircuitBreakerOpenException"/>
    public CircuitBreakerOpenException(string circuitName, DateTimeOffset recoveryAt)
        : base($"Circuit '{circuitName}' is open. Recovery probe allowed after {recoveryAt:O}.")
    {
        CircuitName = circuitName;
        RecoveryAt = recoveryAt;
    }
}

/// <summary>
/// Thrown by the rate-limit handler when the server requests a delay that exceeds
/// <see cref="RateLimitOptions.MaxRetryAfter"/>.
/// </summary>
public sealed class RateLimitExceededException : Exception
{
    /// <summary>The <c>Retry-After</c> delay the server requested.</summary>
    public TimeSpan RetryAfter { get; }

    /// <inheritdoc cref="RateLimitExceededException"/>
    public RateLimitExceededException(TimeSpan retryAfter)
        : base($"Server requested a Retry-After of {retryAfter.TotalSeconds:0.##}s which exceeds the configured maximum.")
    {
        RetryAfter = retryAfter;
    }
}
