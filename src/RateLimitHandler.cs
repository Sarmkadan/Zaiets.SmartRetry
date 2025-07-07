// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Net;
using System.Net.Http.Headers;

namespace Zaiets.SmartRetry;

/// <summary>
/// Configuration for rate-limit-aware retry behaviour.
/// </summary>
public sealed class RateLimitOptions
{
    /// <summary>
    /// HTTP status codes that indicate rate limiting. Defaults to 429 and 503.
    /// </summary>
    public ISet<HttpStatusCode> RateLimitStatusCodes { get; set; } =
        new HashSet<HttpStatusCode> { HttpStatusCode.TooManyRequests, HttpStatusCode.ServiceUnavailable };

    /// <summary>
    /// If the server's <c>Retry-After</c> delay exceeds this value a
    /// <see cref="RateLimitExceededException"/> is thrown instead of waiting.
    /// Default: 5 minutes.
    /// </summary>
    public TimeSpan MaxRetryAfter { get; set; } = TimeSpan.FromMinutes(5);
}

/// <summary>
/// Inspects <see cref="HttpResponseMessage"/> instances and extracts the delay
/// recommended by the server via the <c>Retry-After</c> header.
/// </summary>
public static class RateLimitHandler
{
    /// <summary>
    /// Returns the <c>Retry-After</c> delay when <paramref name="response"/> indicates
    /// rate limiting, or <c>null</c> if the response does not require a back-off.
    /// </summary>
    /// <exception cref="RateLimitExceededException">
    /// Thrown when the server-requested delay exceeds <see cref="RateLimitOptions.MaxRetryAfter"/>.
    /// </exception>
    public static TimeSpan? GetRetryAfterDelay(
        HttpResponseMessage response,
        RateLimitOptions options)
    {
        if (!options.RateLimitStatusCodes.Contains(response.StatusCode))
            return null;

        var delay = ParseRetryAfterHeader(response.Headers.RetryAfter);

        if (delay is null)
            return TimeSpan.Zero; // Rate-limited but no header – let the backoff strategy decide.

        if (delay.Value > options.MaxRetryAfter)
            throw new RateLimitExceededException(delay.Value);

        return delay.Value;
    }

    /// <summary>
    /// Wraps an HTTP call so that <c>HttpRequestException</c>s with a rate-limit
    /// status are automatically retried with the server-supplied delay taken into account.
    /// </summary>
    /// <remarks>
    /// This method is a convenience shim; for full retry configuration use
    /// <see cref="RetryPolicyBuilder"/> with <see cref="RetryPolicyBuilder.RateLimitAware"/>.
    /// </remarks>
    public static async Task<HttpResponseMessage> ExecuteAsync(
        Func<Task<HttpResponseMessage>> operation,
        RateLimitOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new RateLimitOptions();
        int attempts = 0;
        const int maxAttempts = 3;

        while (true)
        {
            attempts++;
            var response = await operation().ConfigureAwait(false);

            TimeSpan? retryDelay;
            try
            {
                retryDelay = GetRetryAfterDelay(response, options);
            }
            catch
            {
                response.Dispose();
                throw;
            }

            if (retryDelay is null || attempts >= maxAttempts)
                return response;

            response.Dispose();
            var delay = retryDelay.Value == TimeSpan.Zero
                ? TimeSpan.FromSeconds(Math.Pow(2, attempts - 1))
                : retryDelay.Value;

            await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
        }
    }

    private static TimeSpan? ParseRetryAfterHeader(RetryConditionHeaderValue? header)
    {
        if (header is null) return null;

        if (header.Delta.HasValue)
            return header.Delta.Value;

        if (header.Date.HasValue)
        {
            var diff = header.Date.Value - DateTimeOffset.UtcNow;
            return diff > TimeSpan.Zero ? diff : TimeSpan.Zero;
        }

        return null;
    }
}
