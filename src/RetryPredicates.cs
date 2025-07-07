// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

using System.Net;
using System.Net.Http;
using System.Net.Sockets;

namespace Zaiets.SmartRetry;

/// <summary>
/// A curated set of ready-to-use retry predicates for common transient failure patterns.
/// Pass these to <see cref="RetryPolicyBuilder.RetryWhen"/> or combine them with
/// standard boolean operators using <see cref="Combine"/>.
/// </summary>
public static class RetryPredicates
{
    // -------------------------------------------------------------------------
    // Network / IO
    // -------------------------------------------------------------------------

    /// <summary>Retries on any <see cref="SocketException"/>.</summary>
    public static readonly Func<Exception, bool> NetworkError =
        ex => ex is SocketException or IOException { InnerException: SocketException };

    /// <summary>Retries on <see cref="TimeoutException"/> or operation cancelled due to timeout.</summary>
    public static readonly Func<Exception, bool> Timeout =
        ex => ex is TimeoutException ||
              (ex is OperationCanceledException oce && oce.CancellationToken != CancellationToken.None);

    // -------------------------------------------------------------------------
    // HTTP
    // -------------------------------------------------------------------------

    /// <summary>
    /// Retries on <see cref="HttpRequestException"/> wrapping transient HTTP status codes:
    /// 408, 429, 500, 502, 503, 504.
    /// </summary>
    public static readonly Func<Exception, bool> TransientHttp =
        ex =>
        {
            if (ex is HttpRequestException hre && hre.StatusCode.HasValue)
            {
                return hre.StatusCode.Value is
                    HttpStatusCode.RequestTimeout or
                    HttpStatusCode.TooManyRequests or
                    HttpStatusCode.InternalServerError or
                    HttpStatusCode.BadGateway or
                    HttpStatusCode.ServiceUnavailable or
                    HttpStatusCode.GatewayTimeout;
            }

            return false;
        };

    /// <summary>
    /// Retries on HTTP 429 (Too Many Requests) specifically – pair with
    /// <see cref="RetryPolicyBuilder.RateLimitAware"/> for header-based delays.
    /// </summary>
    public static readonly Func<Exception, bool> RateLimited =
        ex => ex is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests };

    // -------------------------------------------------------------------------
    // Database / infrastructure
    // -------------------------------------------------------------------------

    /// <summary>
    /// Retries on any exception whose message contains typical transient database
    /// keywords (deadlock, timeout, connection refused).  Works with any DB driver.
    /// </summary>
    public static readonly Func<Exception, bool> TransientDatabase = ex =>
    {
        var msg = ex.Message;
        return msg.Contains("deadlock", StringComparison.OrdinalIgnoreCase) ||
               msg.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
               msg.Contains("connection", StringComparison.OrdinalIgnoreCase) ||
               msg.Contains("transaction", StringComparison.OrdinalIgnoreCase);
    };

    // -------------------------------------------------------------------------
    // Combinators
    // -------------------------------------------------------------------------

    /// <summary>
    /// Returns a predicate that evaluates to <c>true</c> when ANY of
    /// <paramref name="predicates"/> returns <c>true</c>.
    /// </summary>
    public static Func<Exception, bool> Any(params Func<Exception, bool>[] predicates) =>
        ex => predicates.Any(p => p(ex));

    /// <summary>
    /// Returns a predicate that evaluates to <c>true</c> when ALL of
    /// <paramref name="predicates"/> return <c>true</c>.
    /// </summary>
    public static Func<Exception, bool> All(params Func<Exception, bool>[] predicates) =>
        ex => predicates.All(p => p(ex));

    /// <summary>
    /// Returns a predicate that evaluates to <c>true</c> for any exception that is
    /// an instance of <typeparamref name="TException"/> or one of its subclasses.
    /// </summary>
    public static Func<Exception, bool> OfType<TException>() where TException : Exception =>
        ex => ex is TException;

    /// <summary>
    /// Combines multiple predicates. Alias for <see cref="Any"/>.
    /// </summary>
    public static Func<Exception, bool> Combine(params Func<Exception, bool>[] predicates) =>
        Any(predicates);
}
