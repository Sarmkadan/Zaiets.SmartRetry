// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.SmartRetry;

/// <summary>
/// Configures the behaviour of a retry policy.
/// </summary>
public sealed class RetryOptions
{
    /// <summary>Maximum number of attempts, including the first call. Default: 3.</summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>Base delay applied between attempts. Default: 1 second.</summary>
    public TimeSpan BaseDelay { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>Upper bound on any computed delay. Default: 30 seconds.</summary>
    public TimeSpan MaxDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Backoff strategy used to compute inter-attempt delays.</summary>
    public BackoffStrategy BackoffStrategy { get; set; } = BackoffStrategy.Exponential;

    /// <summary>Jitter mode applied on top of the computed delay.</summary>
    public JitterMode JitterMode { get; set; } = JitterMode.Full;

    /// <summary>Multiplier applied when using exponential backoff. Default: 2.0.</summary>
    public double ExponentialBase { get; set; } = 2.0;

    /// <summary>
    /// Exception types that should trigger a retry.
    /// When empty, all exceptions are retried.
    /// </summary>
    public IList<Type> RetryOnExceptions { get; set; } = [];

    /// <summary>
    /// Optional delegate to inspect an exception and decide whether to retry.
    /// Evaluated after <see cref="RetryOnExceptions"/>.
    /// </summary>
    public Func<Exception, bool>? ShouldRetry { get; set; }

    /// <summary>
    /// Callback invoked after each failed attempt. Receives the current
    /// <see cref="RetryContext"/> and may be used for logging or telemetry.
    /// </summary>
    public Func<RetryContext, Task>? OnRetry { get; set; }

    /// <summary>Circuit-breaker options. Null means circuit-breaker is disabled.</summary>
    public CircuitBreakerOptions? CircuitBreaker { get; set; }

    /// <summary>
    /// When true the library inspects HTTP 429 / 503 responses and respects
    /// <c>Retry-After</c> headers automatically.
    /// </summary>
    public bool RateLimitAware { get; set; } = false;

    internal RetryOptions Clone() => (RetryOptions)MemberwiseClone();
}

/// <summary>Defines how the delay grows between attempts.</summary>
public enum BackoffStrategy
{
    /// <summary>Constant delay equal to <see cref="RetryOptions.BaseDelay"/>.</summary>
    Constant,

    /// <summary>Delay grows linearly: attempt × base.</summary>
    Linear,

    /// <summary>Delay grows exponentially: base × multiplier^(attempt-1).</summary>
    Exponential
}

/// <summary>Controls how randomness is added to avoid thundering-herd problems.</summary>
public enum JitterMode
{
    /// <summary>No jitter – use the raw computed delay.</summary>
    None,

    /// <summary>Random value uniformly distributed between 0 and the computed delay.</summary>
    Full,

    /// <summary>Random value in [base, 3 × previous_delay] (decorrelated jitter).</summary>
    Decorrelated,

    /// <summary>Half the delay is fixed, half is random: delay/2 + rand(0, delay/2).</summary>
    Equal
}
