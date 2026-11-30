using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The sound of a <see cref="PlayTestApplication"/> (<see cref="PlayTestApplication.Audio"/>): whether it reaches the
/// speakers, and the page's Web Audio contexts as Chrome and Edge report them, for assertions such as "audio is running
/// and its clock advances". Whether it SOUNDS right stays a matter for a person listening.
/// </summary>
/// <remarks>
/// Sound may always start without a click (the browsers are started with autoplay allowed), so a test needs no
/// artificial gesture. Firefox's protocol has no route to a page's audio: the reads fail there with
/// <see cref="PlayTestNotSupportedException"/>. Assert states and an advancing clock, never an exact sample rate or
/// buffer size: those depend on the machine's sound device.
/// </remarks>
public sealed class PlayTestAudio
{
    /// <summary>How long <see cref="WaitForRunningAsync"/> waits between two reads.</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>How far a context's clock must move between two reads to count as advancing, in seconds.</summary>
    private const double ClockStep = 0.05;

    internal PlayTestAudio(bool audible)
    {
        Audible = audible;
    }

    /// <summary>
    /// Gets a value indicating whether the sound reaches the speakers (false unless the run opted in with
    /// <c>--audible</c>, <c>CODEBRIX_PLAYTEST_AUDIBLE</c>, <c>CodeBrixPlayTestAudible</c> or
    /// <see cref="PlayTestOptions.Audible"/>); a muted browser still runs its audio, so the observations are the same.
    /// </summary>
    public bool Audible { get; }

    /// <summary>Gets a value indicating whether sound may start without a click: always true under PlayTest.</summary>
    public bool StartsWithoutUserGesture => true;

    /// <summary>
    /// The Web Audio contexts of the page's current document, in the order the page created them, each with its clock
    /// read now (realtime contexts).
    /// </summary>
    /// <param name="page">A page of PlayTest's.</param>
    /// <returns>The contexts (none when the page has made no audio context).</returns>
    /// <exception cref="ArgumentException">The page is not one of PlayTest's.</exception>
    /// <exception cref="PlayTestNotSupportedException">Firefox ("Observing audio contexts is not supported on Firefox; this test cannot pass on Firefox.").</exception>
    public Task<IReadOnlyList<PlayTestAudioContext>> ContextsAsync(IPage page)
    {
        var impl = PageOf(page);
        return impl.RunAsync("audio.contexts", null, _ => ReadAsync(impl, CancellationToken.None));
    }

    /// <summary>
    /// Waits until the page has a realtime audio context that is running and whose clock advances between two reads, and
    /// returns it (as last read).
    /// </summary>
    /// <param name="page">A page of PlayTest's.</param>
    /// <param name="timeout">Milliseconds; null for <see cref="PlayTestApplication.DefaultWaitTimeout"/>.</param>
    /// <returns>The running context.</returns>
    /// <exception cref="ArgumentException">The page is not one of PlayTest's.</exception>
    /// <exception cref="PlayTestNotSupportedException">Firefox.</exception>
    /// <exception cref="PlayTestException">No such context within the time limit; the message says what was seen last.</exception>
    public Task<PlayTestAudioContext> WaitForRunningAsync(IPage page, float? timeout = null)
    {
        var impl = PageOf(page);
        var limit = timeout ?? PlayTestApplication.DefaultWaitTimeout;
        if (limit <= 0 || !float.IsFinite(limit))
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "The timeout is a positive number of milliseconds.");
        }
        return impl.RunAsync("audio.waitForRunning", null, async action =>
        {
            action.Step("waiting for a running audio context whose clock advances");
            var clock = Stopwatch.StartNew();
            var first = new Dictionary<string, double>(StringComparer.Ordinal);
            IReadOnlyList<PlayTestAudioContext> last = Array.Empty<PlayTestAudioContext>();
            while (true)
            {
                last = await ReadAsync(impl, CancellationToken.None).ConfigureAwait(false);
                foreach (var context in last.Where(c => c.Type == "realtime" && c.IsRunning && c.CurrentTime != null))
                {
                    if (!first.TryGetValue(context.Id, out var start))
                    {
                        first[context.Id] = context.CurrentTime.Value;
                    }
                    else if (context.CurrentTime.Value - start >= ClockStep)
                    {
                        return context;
                    }
                }
                if (clock.Elapsed.TotalMilliseconds >= limit)
                {
                    throw new PlayTestException("Timed out after " + limit.ToString("0.##", CultureInfo.InvariantCulture)
                                                + " ms waiting for a running audio context whose clock advances. Last seen: "
                                                + (last.Count == 0 ? "no audio context" : string.Join("; ", last.Select(c => c.ToString()))) + ".");
                }
                impl.ThrowIfClosed();
                await Task.Delay(PollInterval).ConfigureAwait(false);
            }
        });
    }

    private static async Task<IReadOnlyList<PlayTestAudioContext>> ReadAsync(PageImpl page, CancellationToken cancellationToken)
    {
        var contexts = await page.Backend.GetAudioContextsAsync(page.BackendPage, cancellationToken).ConfigureAwait(false);
        return contexts.Select(c => new PlayTestAudioContext(c.Id, c.Type, c.State, c.SampleRate, c.CallbackBufferSize, c.MaxOutputChannelCount,
            c.CurrentTime, c.RenderCapacity)).ToArray();
    }

    private static PageImpl PageOf(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page as PageImpl ?? throw new ArgumentException("The page is not one of PlayTest's.", nameof(page));
    }
}

/// <summary>One Web Audio context of a page, as the browser reported it at the read (<see cref="PlayTestAudio"/>).</summary>
public sealed class PlayTestAudioContext
{
    internal PlayTestAudioContext(string id, string type, string state, double sampleRate, double callbackBufferSize, double maxOutputChannelCount,
        double? currentTime, double? renderCapacity)
    {
        Id = id;
        Type = type;
        State = state;
        SampleRate = sampleRate;
        CallbackBufferSize = callbackBufferSize;
        MaxOutputChannelCount = maxOutputChannelCount;
        CurrentTime = currentTime;
        RenderCapacity = renderCapacity;
    }

    /// <summary>Gets the browser's id of the context.</summary>
    public string Id { get; }

    /// <summary>Gets the kind of context: "realtime" (an AudioContext) or "offline" (an OfflineAudioContext).</summary>
    public string Type { get; }

    /// <summary>Gets the context's state: "suspended", "running" or "closed".</summary>
    public string State { get; }

    /// <summary>Gets a value indicating whether the context is running.</summary>
    public bool IsRunning => State == "running";

    /// <summary>Gets the sample rate in hertz (depends on the machine's sound device: do not assert an exact value).</summary>
    public double SampleRate { get; }

    /// <summary>Gets the render callback's buffer size in frames (depends on the machine).</summary>
    public double CallbackBufferSize { get; }

    /// <summary>Gets the most output channels the context's destination offers.</summary>
    public double MaxOutputChannelCount { get; }

    /// <summary>Gets the context's clock in seconds at the read (realtime contexts), or null.</summary>
    public double? CurrentTime { get; }

    /// <summary>Gets the share of the render time budget used at the read (realtime contexts), or null.</summary>
    public double? RenderCapacity { get; }

    /// <summary>Describes the context in one line.</summary>
    /// <returns>For example "realtime running, 48000 Hz, clock 2.987 s".</returns>
    public override string ToString()
        => Type + " " + State + ", " + SampleRate.ToString("0", CultureInfo.InvariantCulture) + " Hz"
           + (CurrentTime != null ? ", clock " + CurrentTime.Value.ToString("0.000", CultureInfo.InvariantCulture) + " s" : "");
}
