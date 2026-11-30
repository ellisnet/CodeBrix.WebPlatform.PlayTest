using System;
using System.Globalization;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Hosting;

/// <summary>
/// The attached mode: a site that is already running, at an address the caller gives. Nothing is started, and nothing
/// is stopped at disposal; the site is only checked to answer.
/// </summary>
internal sealed class AttachedHost : IApplicationHost
{
    /// <summary>How long an attach waits for the site to answer, in milliseconds.</summary>
    public const float AnswerTimeout = 10000;

    private AttachedHost(Uri baseAddress)
    {
        BaseAddress = baseAddress;
        Description = "the site at " + baseAddress;
    }

    /// <inheritdoc/>
    public PlayTestHostingMode Mode => PlayTestHostingMode.Attached;

    /// <inheritdoc/>
    public Uri BaseAddress { get; }

    /// <inheritdoc/>
    public string EnvironmentName => null;

    /// <inheritdoc/>
    public IServiceProvider Services => null;

    /// <inheritdoc/>
    public string Description { get; }

    /// <summary>Checks that the site answers.</summary>
    /// <param name="url">The site's address.</param>
    /// <param name="timeout">How long to wait for an answer, in milliseconds.</param>
    /// <returns>The host.</returns>
    /// <exception cref="ArgumentException">Not an absolute http or https URL.</exception>
    /// <exception cref="PlayTestException">Nothing answered at the address in time.</exception>
    public static async Task<AttachedHost> AttachAsync(string url, float timeout = AnswerTimeout)
    {
        var address = HttpProbe.ToBaseAddress(url, nameof(url));
        if (!await HttpProbe.WaitUntilAnswersAsync(address, TimeSpan.FromMilliseconds(timeout), null).ConfigureAwait(false))
        {
            throw new PlayTestException("Nothing answered at " + address + " within " + timeout.ToString("0", CultureInfo.InvariantCulture)
                                        + " ms. AttachAsync tests a site that is already running: start it first, or let PlayTest start it "
                                        + "(LaunchAsync<Program> inside the test process, or LaunchProcessAsync as a separate program).");
        }
        return new AttachedHost(address);
    }

    /// <summary>Leaves the site running.</summary>
    /// <returns>The work.</returns>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
