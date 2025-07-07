// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.SmartRetry;

/// <summary>
/// A compiled retry policy for operations that return <typeparamref name="TResult"/>.
/// Obtain an instance through <see cref="SmartRetry.Policy"/> or <see cref="RetryPolicyBuilder"/>.
/// </summary>
public sealed class SmartRetryPolicy<TResult>
{
    private readonly RetryOptions _options;
    private readonly string _operationKey;
    private readonly CircuitBreaker? _circuitBreaker;

    [ThreadStatic]
    private static Random? _rng;
    private static Random Rng => _rng ??= new Random();

    internal SmartRetryPolicy(RetryOptions options, string operationKey, CircuitBreaker? circuitBreaker)
    {
        _options = options;
        _operationKey = operationKey;
        _circuitBreaker = circuitBreaker;
    }

    /// <summary>
    /// Executes <paramref name="operation"/> with the configured retry policy.
    /// </summary>
    /// <exception cref="RetryExhaustedException">Thrown when all attempts fail.</exception>
    /// <exception cref="CircuitBreakerOpenException">Thrown when the circuit is open.</exception>
    public async Task<TResult> ExecuteAsync(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        var startedAt = DateTimeOffset.UtcNow;
        Exception? lastException = null;
        TimeSpan previousDelay = TimeSpan.Zero;

        for (int attempt = 1; attempt <= _options.MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _circuitBreaker?.ThrowIfOpen();

            try
            {
                var result = await operation(cancellationToken).ConfigureAwait(false);
                _circuitBreaker?.RecordSuccess();
                return result;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (CircuitBreakerOpenException)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastException = ex;
                _circuitBreaker?.RecordFailure();

                if (!ShouldRetry(ex) || attempt == _options.MaxAttempts)
                    break;

                var raw = BackoffCalculator.ComputeRaw(attempt, _options);
                var delay = BackoffCalculator.ApplyJitter(raw, previousDelay, _options, Rng);
                previousDelay = delay;

                var ctx = new RetryContext(_operationKey, attempt, _options.MaxAttempts, ex, delay, startedAt);

                if (_options.OnRetry is not null)
                    await _options.OnRetry(ctx).ConfigureAwait(false);

                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
        }

        throw new RetryExhaustedException(
            _options.MaxAttempts,
            DateTimeOffset.UtcNow - startedAt,
            lastException!);
    }

    /// <summary>Synchronous overload. Runs the async path on the thread-pool.</summary>
    public TResult Execute(Func<TResult> operation) =>
        ExecuteAsync(_ => Task.FromResult(operation()), CancellationToken.None)
            .GetAwaiter().GetResult();

    private bool ShouldRetry(Exception ex)
    {
        if (_options.RetryOnExceptions.Count > 0)
        {
            var exType = ex.GetType();
            bool typeMatch = _options.RetryOnExceptions.Any(t => t.IsAssignableFrom(exType));
            if (!typeMatch && _options.ShouldRetry is null) return false;
            if (typeMatch) return true;
        }

        return _options.ShouldRetry?.Invoke(ex) ?? true;
    }
}

/// <summary>
/// A compiled retry policy for operations that return no value (<see cref="Task"/>).
/// </summary>
public sealed class SmartRetryPolicy
{
    private readonly RetryOptions _options;
    private readonly string _operationKey;
    private readonly CircuitBreaker? _circuitBreaker;

    [ThreadStatic]
    private static Random? _rng;
    private static Random Rng => _rng ??= new Random();

    internal SmartRetryPolicy(RetryOptions options, string operationKey, CircuitBreaker? circuitBreaker)
    {
        _options = options;
        _operationKey = operationKey;
        _circuitBreaker = circuitBreaker;
    }

    /// <summary>
    /// Executes <paramref name="operation"/> with the configured retry policy.
    /// </summary>
    public async Task ExecuteAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        var startedAt = DateTimeOffset.UtcNow;
        Exception? lastException = null;
        TimeSpan previousDelay = TimeSpan.Zero;

        for (int attempt = 1; attempt <= _options.MaxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            _circuitBreaker?.ThrowIfOpen();

            try
            {
                await operation(cancellationToken).ConfigureAwait(false);
                _circuitBreaker?.RecordSuccess();
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (CircuitBreakerOpenException)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastException = ex;
                _circuitBreaker?.RecordFailure();

                if (!ShouldRetry(ex) || attempt == _options.MaxAttempts)
                    break;

                var raw = BackoffCalculator.ComputeRaw(attempt, _options);
                var delay = BackoffCalculator.ApplyJitter(raw, previousDelay, _options, Rng);
                previousDelay = delay;

                var ctx = new RetryContext(_operationKey, attempt, _options.MaxAttempts, ex, delay, startedAt);

                if (_options.OnRetry is not null)
                    await _options.OnRetry(ctx).ConfigureAwait(false);

                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
        }

        throw new RetryExhaustedException(
            _options.MaxAttempts,
            DateTimeOffset.UtcNow - startedAt,
            lastException!);
    }

    /// <summary>Synchronous overload.</summary>
    public void Execute(Action operation) =>
        ExecuteAsync(_ => { operation(); return Task.CompletedTask; }, CancellationToken.None)
            .GetAwaiter().GetResult();

    private bool ShouldRetry(Exception ex)
    {
        if (_options.RetryOnExceptions.Count > 0)
        {
            var exType = ex.GetType();
            bool typeMatch = _options.RetryOnExceptions.Any(t => t.IsAssignableFrom(exType));
            if (!typeMatch && _options.ShouldRetry is null) return false;
            if (typeMatch) return true;
        }

        return _options.ShouldRetry?.Invoke(ex) ?? true;
    }
}
