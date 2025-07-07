// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.SmartRetry;

/// <summary>
/// Entry point for the SmartRetry library.
/// </summary>
/// <example>
/// <code>
/// // Simple exponential backoff
/// var result = await SmartRetry.Policy()
///     .WithMaxAttempts(4)
///     .WithExponentialBackoff(TimeSpan.FromSeconds(1))
///     .WithJitter()
///     .RetryOn&lt;HttpRequestException&gt;()
///     .Build&lt;string&gt;()
///     .ExecuteAsync(ct => httpClient.GetStringAsync(url, ct));
///
/// // Pre-built common policies
/// await SmartRetry.Defaults.HttpResilience
///     .ExecuteAsync(ct => httpClient.GetAsync(url, ct));
/// </code>
/// </example>
public static class SmartRetry
{
    /// <summary>
    /// Creates a new <see cref="RetryPolicyBuilder"/> with default settings
    /// (3 attempts, exponential backoff from 1 s, full jitter).
    /// </summary>
    public static RetryPolicyBuilder Policy() => new RetryPolicyBuilder()
        .WithMaxAttempts(3)
        .WithExponentialBackoff(TimeSpan.FromSeconds(1))
        .WithJitter();

    /// <summary>
    /// Creates a <see cref="RetryPolicyBuilder"/> with no pre-configured defaults –
    /// suitable when you want to set every option explicitly.
    /// </summary>
    public static RetryPolicyBuilder EmptyPolicy() => new();

    /// <summary>
    /// Pre-built policies for common scenarios. Each property returns a new policy
    /// instance so callers may further customise them without affecting others.
    /// </summary>
    public static class Defaults
    {
        /// <summary>
        /// Retries transient HTTP errors (408, 429, 500, 502, 503, 504) up to 4 times
        /// with exponential backoff (1 s base, max 30 s) and full jitter.
        /// </summary>
        public static SmartRetryPolicy<System.Net.Http.HttpResponseMessage> HttpResilience =>
            Policy()
                .WithMaxAttempts(4)
                .WithExponentialBackoff(TimeSpan.FromSeconds(1))
                .WithMaxDelay(TimeSpan.FromSeconds(30))
                .WithJitter()
                .RetryWhen(RetryPredicates.TransientHttp)
                .Named("http-resilience")
                .Build<System.Net.Http.HttpResponseMessage>();

        /// <summary>
        /// Retries transient database errors (deadlock, timeout, connection) up to 3 times
        /// with linear backoff starting at 500 ms.
        /// </summary>
        public static SmartRetryPolicy Database =>
            Policy()
                .WithMaxAttempts(3)
                .WithLinearBackoff(TimeSpan.FromMilliseconds(500))
                .WithJitter(JitterMode.Equal)
                .RetryWhen(RetryPredicates.TransientDatabase)
                .Named("database")
                .Build();

        /// <summary>
        /// Aggressive short-delay policy for idempotent in-process calls
        /// (e.g. cache misses, optimistic concurrency retries).
        /// 5 attempts, constant 50 ms, no jitter.
        /// </summary>
        public static SmartRetryPolicy InProcess =>
            EmptyPolicy()
                .WithMaxAttempts(5)
                .WithConstantDelay(TimeSpan.FromMilliseconds(50))
                .WithoutJitter()
                .Named("in-process")
                .Build();

        /// <summary>
        /// Rate-limit-aware HTTP policy that respects <c>Retry-After</c> headers.
        /// </summary>
        public static SmartRetryPolicy<System.Net.Http.HttpResponseMessage> RateLimitAwareHttp =>
            Policy()
                .WithMaxAttempts(5)
                .WithExponentialBackoff(TimeSpan.FromSeconds(2))
                .WithMaxDelay(TimeSpan.FromMinutes(2))
                .WithJitter(JitterMode.Decorrelated)
                .RateLimitAware()
                .RetryWhen(RetryPredicates.RateLimited)
                .Named("rate-limit-aware-http")
                .Build<System.Net.Http.HttpResponseMessage>();
    }

    /// <summary>
    /// Creates a stand-alone <see cref="CircuitBreaker"/> that can be shared across
    /// multiple policies via <see cref="RetryPolicyBuilder.WithSharedCircuitBreaker"/>.
    /// </summary>
    /// <param name="name">Logical name of the downstream resource (used in exceptions and callbacks).</param>
    /// <param name="failureThreshold">Consecutive failures before opening. Default: 5.</param>
    /// <param name="recoveryTime">Time before allowing a probe. Default: 30 s.</param>
    public static CircuitBreaker CreateCircuitBreaker(
        string name,
        int failureThreshold = 5,
        TimeSpan? recoveryTime = null) =>
        new CircuitBreaker(name, new CircuitBreakerOptions
        {
            FailureThreshold = failureThreshold,
            RecoveryTime = recoveryTime ?? TimeSpan.FromSeconds(30)
        });
}
