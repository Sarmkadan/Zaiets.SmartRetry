// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.SmartRetry;

/// <summary>
/// Fluent builder for constructing <see cref="SmartRetryPolicy{T}"/> and
/// <see cref="SmartRetryPolicy"/> instances.
/// </summary>
public sealed class RetryPolicyBuilder
{
    private readonly RetryOptions _options = new();
    private string _operationKey = "operation";
    private CircuitBreaker? _sharedCircuitBreaker;

    // -------------------------------------------------------------------------
    // Attempt limits
    // -------------------------------------------------------------------------

    /// <summary>Sets the maximum number of total attempts (first call + retries).</summary>
    public RetryPolicyBuilder WithMaxAttempts(int maxAttempts)
    {
        if (maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxAttempts), "Must be at least 1.");
        _options.MaxAttempts = maxAttempts;
        return this;
    }

    // -------------------------------------------------------------------------
    // Backoff
    // -------------------------------------------------------------------------

    /// <summary>Uses a constant delay between every attempt.</summary>
    public RetryPolicyBuilder WithConstantDelay(TimeSpan delay)
    {
        _options.BackoffStrategy = BackoffStrategy.Constant;
        _options.BaseDelay = delay;
        return this;
    }

    /// <summary>Uses a linearly growing delay (attempt × base).</summary>
    public RetryPolicyBuilder WithLinearBackoff(TimeSpan baseDelay)
    {
        _options.BackoffStrategy = BackoffStrategy.Linear;
        _options.BaseDelay = baseDelay;
        return this;
    }

    /// <summary>
    /// Uses exponential backoff: <c>base × multiplier^(attempt-1)</c>.
    /// </summary>
    /// <param name="baseDelay">Starting delay.</param>
    /// <param name="multiplier">Exponential base. Default: 2.0.</param>
    public RetryPolicyBuilder WithExponentialBackoff(TimeSpan baseDelay, double multiplier = 2.0)
    {
        _options.BackoffStrategy = BackoffStrategy.Exponential;
        _options.BaseDelay = baseDelay;
        _options.ExponentialBase = multiplier;
        return this;
    }

    /// <summary>Caps the maximum delay at <paramref name="maxDelay"/>.</summary>
    public RetryPolicyBuilder WithMaxDelay(TimeSpan maxDelay)
    {
        _options.MaxDelay = maxDelay;
        return this;
    }

    // -------------------------------------------------------------------------
    // Jitter
    // -------------------------------------------------------------------------

    /// <summary>
    /// Enables full jitter (default) – delay is uniformly random between 0 and the computed value.
    /// Ideal for reducing correlated retries across many clients.
    /// </summary>
    public RetryPolicyBuilder WithJitter(JitterMode mode = JitterMode.Full)
    {
        _options.JitterMode = mode;
        return this;
    }

    /// <summary>Disables jitter – the raw computed delay is used as-is.</summary>
    public RetryPolicyBuilder WithoutJitter()
    {
        _options.JitterMode = JitterMode.None;
        return this;
    }

    // -------------------------------------------------------------------------
    // Exception filtering
    // -------------------------------------------------------------------------

    /// <summary>Retries only when the thrown exception is of type <typeparamref name="TException"/>.</summary>
    public RetryPolicyBuilder RetryOn<TException>() where TException : Exception
    {
        _options.RetryOnExceptions.Add(typeof(TException));
        return this;
    }

    /// <summary>
    /// Retries only when <paramref name="predicate"/> returns <c>true</c> for the thrown exception.
    /// When combined with <see cref="RetryOn{TException}"/>, both conditions are evaluated (OR).
    /// </summary>
    public RetryPolicyBuilder RetryWhen(Func<Exception, bool> predicate)
    {
        var existing = _options.ShouldRetry;
        _options.ShouldRetry = existing is null
            ? predicate
            : ex => existing(ex) || predicate(ex);
        return this;
    }

    // -------------------------------------------------------------------------
    // Callbacks
    // -------------------------------------------------------------------------

    /// <summary>
    /// Registers an async callback invoked after each failed attempt.
    /// Useful for logging, metrics, or alerting.
    /// </summary>
    public RetryPolicyBuilder OnRetry(Func<RetryContext, Task> callback)
    {
        _options.OnRetry = callback;
        return this;
    }

    /// <summary>Synchronous overload of <see cref="OnRetry(Func{RetryContext, Task})"/>.</summary>
    public RetryPolicyBuilder OnRetry(Action<RetryContext> callback)
    {
        _options.OnRetry = ctx => { callback(ctx); return Task.CompletedTask; };
        return this;
    }

    // -------------------------------------------------------------------------
    // Circuit breaker
    // -------------------------------------------------------------------------

    /// <summary>Attaches a circuit breaker with the specified thresholds.</summary>
    public RetryPolicyBuilder WithCircuitBreaker(
        int failureThreshold = 5,
        TimeSpan? recoveryTime = null,
        int successThresholdInHalfOpen = 1,
        Action<CircuitState, CircuitState>? onStateChanged = null)
    {
        _options.CircuitBreaker = new CircuitBreakerOptions
        {
            FailureThreshold = failureThreshold,
            RecoveryTime = recoveryTime ?? TimeSpan.FromSeconds(30),
            SuccessThresholdInHalfOpen = successThresholdInHalfOpen,
            OnStateChanged = onStateChanged
        };
        return this;
    }

    /// <summary>
    /// Attaches a pre-built <see cref="CircuitBreaker"/> so that multiple policies
    /// can share a single breaker state (e.g. for the same downstream service).
    /// </summary>
    public RetryPolicyBuilder WithSharedCircuitBreaker(CircuitBreaker circuitBreaker)
    {
        _sharedCircuitBreaker = circuitBreaker;
        return this;
    }

    // -------------------------------------------------------------------------
    // Rate limiting
    // -------------------------------------------------------------------------

    /// <summary>
    /// Enables rate-limit awareness: the policy will honour <c>Retry-After</c>
    /// headers returned by HTTP 429/503 responses.
    /// </summary>
    public RetryPolicyBuilder RateLimitAware(bool enabled = true)
    {
        _options.RateLimitAware = enabled;
        return this;
    }

    // -------------------------------------------------------------------------
    // Naming
    // -------------------------------------------------------------------------

    /// <summary>
    /// Sets a human-readable key included in <see cref="RetryContext.OperationKey"/>
    /// and log output. Defaults to <c>"operation"</c>.
    /// </summary>
    public RetryPolicyBuilder Named(string operationKey)
    {
        _operationKey = operationKey ?? throw new ArgumentNullException(nameof(operationKey));
        return this;
    }

    // -------------------------------------------------------------------------
    // Build
    // -------------------------------------------------------------------------

    /// <summary>Builds a retry policy for operations that return <typeparamref name="TResult"/>.</summary>
    public SmartRetryPolicy<TResult> Build<TResult>()
    {
        var cb = _sharedCircuitBreaker ??
                 (_options.CircuitBreaker is not null
                     ? new CircuitBreaker(_operationKey, _options.CircuitBreaker)
                     : null);

        return new SmartRetryPolicy<TResult>(_options.Clone(), _operationKey, cb);
    }

    /// <summary>Builds a retry policy for operations that return no value.</summary>
    public SmartRetryPolicy Build()
    {
        var cb = _sharedCircuitBreaker ??
                 (_options.CircuitBreaker is not null
                     ? new CircuitBreaker(_operationKey, _options.CircuitBreaker)
                     : null);

        return new SmartRetryPolicy(_options.Clone(), _operationKey, cb);
    }
}
