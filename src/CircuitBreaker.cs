// =============================================================================
// Author: Vladyslav Zaiets | https://sarmkadan.com
// CTO & Software Architect
// =============================================================================

namespace Zaiets.SmartRetry;

/// <summary>Current state of a circuit breaker.</summary>
public enum CircuitState
{
    /// <summary>Normal operation – all requests pass through.</summary>
    Closed,

    /// <summary>Too many failures – requests are rejected immediately.</summary>
    Open,

    /// <summary>Recovery probe allowed – one request passes through to test the service.</summary>
    HalfOpen
}

/// <summary>
/// Options governing circuit-breaker behaviour.
/// </summary>
public sealed class CircuitBreakerOptions
{
    /// <summary>Number of consecutive failures before opening the circuit. Default: 5.</summary>
    public int FailureThreshold { get; set; } = 5;

    /// <summary>
    /// Minimum number of requests in a sampling window before the failure-rate check
    /// can trip the breaker. Default: 10 (ignored when using consecutive-failure mode).
    /// </summary>
    public int MinimumThroughput { get; set; } = 10;

    /// <summary>How long the circuit stays open before allowing a probe. Default: 30 s.</summary>
    public TimeSpan RecoveryTime { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Number of consecutive successes in HalfOpen state required to close the circuit.
    /// Default: 1.
    /// </summary>
    public int SuccessThresholdInHalfOpen { get; set; } = 1;

    /// <summary>Optional callback invoked whenever the circuit state changes.</summary>
    public Action<CircuitState, CircuitState>? OnStateChanged { get; set; }
}

/// <summary>
/// Thread-safe circuit breaker keyed by an operation name.
/// Implements the consecutive-failure model: after <see cref="CircuitBreakerOptions.FailureThreshold"/>
/// consecutive failures the circuit opens; after <see cref="CircuitBreakerOptions.RecoveryTime"/>
/// it transitions to HalfOpen and allows one probe request.
/// </summary>
public sealed class CircuitBreaker
{
    private readonly CircuitBreakerOptions _options;
    private readonly string _name;
    private readonly object _lock = new();

    private CircuitState _state = CircuitState.Closed;
    private int _consecutiveFailures;
    private int _halfOpenSuccesses;
    private DateTimeOffset _openedAt;

    /// <summary>Initialises a new circuit breaker with the given name and options.</summary>
    public CircuitBreaker(string name, CircuitBreakerOptions options)
    {
        _name = name;
        _options = options;
    }

    /// <summary>Current state of the circuit.</summary>
    public CircuitState State
    {
        get
        {
            lock (_lock) return EvaluateState();
        }
    }

    /// <summary>
    /// Called before each attempt. Throws <see cref="CircuitBreakerOpenException"/>
    /// if the circuit is open and the recovery window has not elapsed.
    /// </summary>
    internal void ThrowIfOpen()
    {
        lock (_lock)
        {
            var current = EvaluateState();
            if (current == CircuitState.Open)
            {
                var recoveryAt = _openedAt + _options.RecoveryTime;
                throw new CircuitBreakerOpenException(_name, recoveryAt);
            }
        }
    }

    /// <summary>Records a successful operation outcome.</summary>
    internal void RecordSuccess()
    {
        lock (_lock)
        {
            var prev = _state;
            _consecutiveFailures = 0;

            if (_state == CircuitState.HalfOpen)
            {
                _halfOpenSuccesses++;
                if (_halfOpenSuccesses >= _options.SuccessThresholdInHalfOpen)
                {
                    _state = CircuitState.Closed;
                    _halfOpenSuccesses = 0;
                    NotifyStateChange(prev, _state);
                }
            }
        }
    }

    /// <summary>Records a failed operation outcome.</summary>
    internal void RecordFailure()
    {
        lock (_lock)
        {
            var prev = _state;

            if (_state == CircuitState.HalfOpen)
            {
                // Probe failed – re-open the circuit.
                _halfOpenSuccesses = 0;
                _state = CircuitState.Open;
                _openedAt = DateTimeOffset.UtcNow;
                NotifyStateChange(prev, _state);
                return;
            }

            _consecutiveFailures++;
            if (_consecutiveFailures >= _options.FailureThreshold && _state == CircuitState.Closed)
            {
                _state = CircuitState.Open;
                _openedAt = DateTimeOffset.UtcNow;
                NotifyStateChange(prev, _state);
            }
        }
    }

    /// <summary>Manually resets the circuit to Closed state.</summary>
    public void Reset()
    {
        lock (_lock)
        {
            var prev = _state;
            _state = CircuitState.Closed;
            _consecutiveFailures = 0;
            _halfOpenSuccesses = 0;
            if (prev != CircuitState.Closed)
                NotifyStateChange(prev, _state);
        }
    }

    // Must be called inside _lock.
    private CircuitState EvaluateState()
    {
        if (_state == CircuitState.Open &&
            DateTimeOffset.UtcNow >= _openedAt + _options.RecoveryTime)
        {
            var prev = _state;
            _state = CircuitState.HalfOpen;
            _halfOpenSuccesses = 0;
            NotifyStateChange(prev, _state);
        }

        return _state;
    }

    private void NotifyStateChange(CircuitState from, CircuitState to)
    {
        if (from != to)
            _options.OnStateChanged?.Invoke(from, to);
    }
}
