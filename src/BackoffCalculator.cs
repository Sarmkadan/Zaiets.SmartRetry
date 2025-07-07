// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.SmartRetry;

/// <summary>
/// Computes inter-attempt delays according to the selected <see cref="BackoffStrategy"/>
/// and <see cref="JitterMode"/>.
/// </summary>
internal static class BackoffCalculator
{
    // Decorrelated jitter tracks the previous delay to compute the next window.
    // It is stored as state in RetryPolicy<T>, not here, so this class stays stateless.

    /// <summary>
    /// Returns the raw delay (without jitter) for a given attempt number.
    /// </summary>
    /// <param name="attempt">1-based attempt number of the attempt that just failed.</param>
    /// <param name="options">Retry configuration.</param>
    internal static TimeSpan ComputeRaw(int attempt, RetryOptions options)
    {
        var retryIndex = attempt - 1; // 0-based

        double totalMs = options.BackoffStrategy switch
        {
            BackoffStrategy.Constant => options.BaseDelay.TotalMilliseconds,

            BackoffStrategy.Linear =>
                options.BaseDelay.TotalMilliseconds * (retryIndex + 1),

            BackoffStrategy.Exponential =>
                options.BaseDelay.TotalMilliseconds * Math.Pow(options.ExponentialBase, retryIndex),

            _ => options.BaseDelay.TotalMilliseconds
        };

        return Cap(TimeSpan.FromMilliseconds(totalMs), options.MaxDelay);
    }

    /// <summary>
    /// Applies jitter to <paramref name="rawDelay"/> and returns the final delay.
    /// </summary>
    /// <param name="rawDelay">Output of <see cref="ComputeRaw"/>.</param>
    /// <param name="previousDelay">
    ///   The delay used in the previous attempt – required for <see cref="JitterMode.Decorrelated"/>.
    ///   Pass <see cref="TimeSpan.Zero"/> for the first retry.
    /// </param>
    /// <param name="options">Retry configuration.</param>
    /// <param name="rng">Shared <see cref="Random"/> instance (thread-local in the caller).</param>
    internal static TimeSpan ApplyJitter(
        TimeSpan rawDelay,
        TimeSpan previousDelay,
        RetryOptions options,
        Random rng)
    {
        double raw = rawDelay.TotalMilliseconds;
        double final = options.JitterMode switch
        {
            JitterMode.None => raw,

            JitterMode.Full => rng.NextDouble() * raw,

            JitterMode.Equal => raw / 2.0 + rng.NextDouble() * (raw / 2.0),

            JitterMode.Decorrelated =>
                // [base, 3 × previous] – grows organically without fixed exponent
                options.BaseDelay.TotalMilliseconds +
                rng.NextDouble() * (3.0 * Math.Max(previousDelay.TotalMilliseconds, options.BaseDelay.TotalMilliseconds) -
                                    options.BaseDelay.TotalMilliseconds),

            _ => raw
        };

        return Cap(TimeSpan.FromMilliseconds(Math.Max(0, final)), options.MaxDelay);
    }

    private static TimeSpan Cap(TimeSpan value, TimeSpan max) =>
        value > max ? max : value;
}
