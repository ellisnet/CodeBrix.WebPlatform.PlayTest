using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The default time limits of a context or of a page, set with <c>SetDefaultTimeout</c> and
/// <c>SetDefaultNavigationTimeout</c>. A page's settings fall back to its context's, the context's to the
/// library defaults: 30 s for actions and navigation (the familiar defaults the contract documents).
/// </summary>
internal sealed class TimeoutSettings
{
    /// <summary>The library default for actions and navigation, in milliseconds.</summary>
    public const float DefaultTimeoutMilliseconds = 30000;

    /// <summary>The library default for retrying assertions, in milliseconds (used from phase 4).</summary>
    public const float DefaultAssertionTimeoutMilliseconds = 5000;

    private readonly TimeoutSettings parent;
    private float? defaultTimeout;
    private float? navigationTimeout;

    /// <summary>Creates the settings.</summary>
    /// <param name="parent">The context's settings for a page; null for a context.</param>
    public TimeoutSettings(TimeoutSettings parent)
    {
        this.parent = parent;
    }

    /// <summary>Sets the default for every operation that takes a time limit.</summary>
    /// <param name="milliseconds">The limit; 0 means none.</param>
    public void SetDefaultTimeout(float milliseconds)
    {
        Validate(milliseconds);
        defaultTimeout = milliseconds;
    }

    /// <summary>Sets the default for navigation and navigation waits.</summary>
    /// <param name="milliseconds">The limit; 0 means none.</param>
    public void SetDefaultNavigationTimeout(float milliseconds)
    {
        Validate(milliseconds);
        navigationTimeout = milliseconds;
    }

    /// <summary>The limit of an action: the explicit value, else the page default, the context default, 30 s.</summary>
    /// <param name="explicitMilliseconds">The call's own Timeout option, or null.</param>
    /// <returns>Milliseconds; 0 means none.</returns>
    public float ActionTimeout(float? explicitMilliseconds)
        => explicitMilliseconds ?? defaultTimeout ?? parent?.ActionTimeout(null) ?? DefaultTimeoutMilliseconds;

    /// <summary>
    /// The limit of a navigation: the explicit value, else the page's navigation default, the page's default,
    /// the context's navigation default, the context's default, 30 s.
    /// </summary>
    /// <param name="explicitMilliseconds">The call's own Timeout option, or null.</param>
    /// <returns>Milliseconds; 0 means none.</returns>
    public float NavigationTimeout(float? explicitMilliseconds)
        => explicitMilliseconds ?? navigationTimeout ?? defaultTimeout ?? parent?.NavigationTimeout(null) ?? DefaultTimeoutMilliseconds;

    private static void Validate(float milliseconds)
    {
        if (float.IsNaN(milliseconds) || milliseconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(milliseconds), "A timeout is a number of milliseconds, 0 or more (0 means no limit).");
        }
    }
}

/// <summary>
/// One operation's time limit, started when the operation starts. Every wait of the operation uses the
/// same deadline, so the limit covers the whole operation, not each step.
/// </summary>
internal sealed class Deadline
{
    private readonly Stopwatch clock = Stopwatch.StartNew();

    /// <summary>Starts a deadline.</summary>
    /// <param name="milliseconds">The limit; 0 means none.</param>
    public Deadline(float milliseconds)
    {
        Milliseconds = milliseconds;
        Limit = milliseconds <= 0 ? System.Threading.Timeout.InfiniteTimeSpan : TimeSpan.FromMilliseconds(milliseconds);
    }

    /// <summary>The limit as given, in milliseconds (0: none).</summary>
    public float Milliseconds { get; }

    /// <summary>The limit (infinite when none).</summary>
    public TimeSpan Limit { get; }

    /// <summary>True when the limit has passed.</summary>
    public bool IsExpired => Limit != System.Threading.Timeout.InfiniteTimeSpan && clock.Elapsed >= Limit;

    /// <summary>The time left (infinite when there is no limit, zero when expired).</summary>
    public TimeSpan Remaining
    {
        get
        {
            if (Limit == System.Threading.Timeout.InfiniteTimeSpan)
            {
                return System.Threading.Timeout.InfiniteTimeSpan;
            }
            var left = Limit - clock.Elapsed;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    /// <summary>The familiar timeout failure: "Timeout 30000ms exceeded." plus what was waited for and the call log.</summary>
    /// <param name="waitingFor">What was waited for, or null.</param>
    /// <param name="callLog">The operation's call log (already formatted), or null.</param>
    /// <returns>The exception to throw.</returns>
    public TimeoutException Expired(string waitingFor, string callLog)
    {
        var message = "Timeout " + Milliseconds.ToString("0.##", CultureInfo.InvariantCulture) + "ms exceeded.";
        if (!string.IsNullOrEmpty(waitingFor))
        {
            message += Environment.NewLine + "Waiting for " + waitingFor + ".";
        }
        if (!string.IsNullOrEmpty(callLog))
        {
            message += Environment.NewLine + callLog;
        }
        return new TimeoutException(message);
    }
}

/// <summary>
/// The one waiting loop of the engine: re-checks a condition whenever its source signals a change, and at a
/// short poll interval in any case (some conditions depend on time, such as the network being idle), until
/// the condition holds or the deadline passes.
/// </summary>
internal static class Waiter
{
    /// <summary>The longest pause between two checks.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>Waits until <paramref name="condition"/> returns true.</summary>
    /// <param name="condition">The check; it may throw to end the wait with a failure.</param>
    /// <param name="changed">A task that completes at the next change of the condition's source, or null to poll only.</param>
    /// <param name="deadline">The operation's deadline.</param>
    /// <param name="waitingFor">What is waited for, in words, for the timeout message.</param>
    /// <param name="callLog">Builds the operation's call log for the timeout message, or null.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The wait.</returns>
    /// <exception cref="TimeoutException">The deadline passed first.</exception>
    public static async Task UntilAsync(Func<bool> condition, Func<Task> changed, Deadline deadline, string waitingFor, Func<string> callLog, CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var signal = changed?.Invoke();
            if (condition())
            {
                return;
            }
            if (deadline.IsExpired)
            {
                throw deadline.Expired(waitingFor, callLog?.Invoke());
            }
            var remaining = deadline.Remaining;
            var pause = remaining == System.Threading.Timeout.InfiniteTimeSpan || remaining > PollInterval ? PollInterval : remaining;
            var delay = Task.Delay(pause, cancellationToken);
            if (signal != null)
            {
                await Task.WhenAny(signal, delay).ConfigureAwait(false);
            }
            else
            {
                await delay.ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    /// <summary>
    /// Runs an operation within the deadline: when the deadline passes first, the operation is abandoned
    /// (its token cancelled) and the familiar timeout failure is thrown.
    /// </summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="operation">The operation; it receives a token cancelled at the deadline.</param>
    /// <param name="deadline">The deadline.</param>
    /// <param name="waitingFor">What is waited for, in words.</param>
    /// <param name="callLog">Builds the call log, or null.</param>
    /// <returns>The result.</returns>
    /// <exception cref="TimeoutException">The deadline passed first.</exception>
    public static async Task<T> WithinAsync<T>(Func<CancellationToken, Task<T>> operation, Deadline deadline, string waitingFor, Func<string> callLog)
    {
        using var cancel = new CancellationTokenSource();
        var remaining = deadline.Remaining;
        if (remaining != System.Threading.Timeout.InfiniteTimeSpan)
        {
            cancel.CancelAfter(remaining);
        }
        try
        {
            return await operation(cancel.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            throw deadline.Expired(waitingFor, callLog?.Invoke());
        }
    }
}
